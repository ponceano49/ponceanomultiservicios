-- Migración para usar compradores/boletos con un único método de pago: transferencia.
-- Ejecutar solo después de confirmar que estas tablas pertenecen a la rifa.
-- El bloque valida duplicados antes de crear el índice y aborta sin modificar datos
-- si encuentra boletos activos repetidos.
BEGIN;

DO $$
BEGIN
	IF to_regclass('public.compradores') IS NULL OR to_regclass('public.boletos') IS NULL THEN
		RAISE EXCEPTION 'No existen public.compradores y public.boletos en este proyecto.';
	END IF;

	IF EXISTS (
		SELECT 1 FROM public.boletos
		WHERE estado IN ('reservado', 'pagado')
		GROUP BY numero_boleto HAVING count(*) > 1
	) THEN
		RAISE EXCEPTION 'Hay números con reservas/pagos duplicados. Corrígelos antes de instalar la rifa.';
	END IF;
END;
$$;

CREATE TABLE IF NOT EXISTS public.rifa_admins (
	id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
	admin_uid uuid NOT NULL REFERENCES auth.users(id) ON DELETE CASCADE,
	created_at timestamptz NOT NULL DEFAULT now()
);

DO $$
BEGIN
	IF NOT EXISTS (
		SELECT 1 FROM information_schema.columns
		WHERE table_schema = 'public' AND table_name = 'rifa_admins'
		  AND column_name = 'admin_uid' AND udt_name = 'uuid'
	) THEN
		RAISE EXCEPTION 'rifa_admins.admin_uid debe ser el UUID del usuario de Supabase Auth.';
	END IF;
	IF EXISTS (
		SELECT 1 FROM public.rifa_admins a
		WHERE a.admin_uid IS NULL OR NOT EXISTS (SELECT 1 FROM auth.users u WHERE u.id = a.admin_uid)
	) THEN
		RAISE EXCEPTION 'Hay administradores sin una cuenta Auth correspondiente; revisa rifa_admins.admin_uid.';
	END IF;
	IF EXISTS (
		SELECT 1 FROM public.rifa_admins
		GROUP BY admin_uid HAVING count(*) > 1
	) THEN
		RAISE EXCEPTION 'Hay UUID de Auth duplicados en rifa_admins.admin_uid; corrígelos antes de continuar.';
	END IF;
END;
$$;

ALTER TABLE public.rifa_admins
	ALTER COLUMN admin_uid SET NOT NULL;

CREATE UNIQUE INDEX IF NOT EXISTS rifa_admins_admin_uid_unique
	ON public.rifa_admins (admin_uid);

DO $$
BEGIN
	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.rifa_admins'::regclass
		  AND conname = 'rifa_admins_admin_uid_fkey'
	) THEN
		ALTER TABLE public.rifa_admins
			ADD CONSTRAINT rifa_admins_admin_uid_fkey
			FOREIGN KEY (admin_uid) REFERENCES auth.users(id) ON DELETE CASCADE;
	END IF;
END;
$$;

CREATE TABLE IF NOT EXISTS public.rifa_settings (
	id boolean PRIMARY KEY DEFAULT true CHECK (id),
	is_published boolean NOT NULL DEFAULT false,
	ticket_price numeric(12,2) NOT NULL DEFAULT 0 CHECK (ticket_price >= 0),
	currency text NOT NULL DEFAULT 'DOP' CHECK (currency IN ('DOP', 'USD')),
	total_tickets integer NOT NULL DEFAULT 1000 CHECK (total_tickets BETWEEN 1 AND 1000000),
	draw_date timestamptz,
	bank_name text NOT NULL DEFAULT '',
	account_type text NOT NULL DEFAULT '',
	account_number text NOT NULL DEFAULT '',
	account_holder text NOT NULL DEFAULT '',
	whatsapp text NOT NULL DEFAULT '',
	contact_email text NOT NULL DEFAULT '',
	updated_at timestamptz NOT NULL DEFAULT now()
);

INSERT INTO public.rifa_settings (id) VALUES (true) ON CONFLICT (id) DO NOTHING;

ALTER TABLE public.boletos
	ADD COLUMN IF NOT EXISTS metodo_pago text NOT NULL DEFAULT 'transferencia';

DO $$
BEGIN
	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.boletos'::regclass AND conname = 'boletos_metodo_pago_check'
	) THEN
		ALTER TABLE public.boletos
			ADD CONSTRAINT boletos_metodo_pago_check
			CHECK (metodo_pago = 'transferencia');
	END IF;
END;
$$;

CREATE UNIQUE INDEX IF NOT EXISTS boletos_numero_activo_unico
	ON public.boletos (numero_boleto)
	WHERE estado IN ('reservado', 'pagado');

ALTER TABLE public.compradores ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.boletos ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.rifa_admins ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.rifa_settings ENABLE ROW LEVEL SECURITY;

-- El acceso a compradores/boletos se realiza exclusivamente mediante RPCs.
-- Revocar evita exposición directa incluso si existen políticas permissive antiguas.
REVOKE ALL ON TABLE public.compradores, public.boletos FROM PUBLIC, anon, authenticated;
REVOKE ALL ON TABLE public.rifa_admins, public.rifa_settings FROM PUBLIC, anon, authenticated;

DROP POLICY IF EXISTS rifa_admins_self_read ON public.rifa_admins;

CREATE OR REPLACE FUNCTION public.rifa_es_admin()
RETURNS boolean
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
	SELECT EXISTS (
		SELECT 1
		FROM public.rifa_admins
		WHERE admin_uid = auth.uid()
	)
$$;

CREATE OR REPLACE FUNCTION public.rifa_public_info()
RETURNS jsonb
LANGUAGE plpgsql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
	s public.rifa_settings%ROWTYPE;
	v_sold integer;
	v_reserved integer;
BEGIN
	SELECT * INTO s FROM public.rifa_settings WHERE id = true;
	IF NOT FOUND THEN RAISE EXCEPTION 'La configuración de la rifa no existe.'; END IF;

	SELECT (count(*) FILTER (WHERE estado = 'pagado'))::integer,
		   (count(*) FILTER (WHERE estado = 'reservado'))::integer
	  INTO v_sold, v_reserved
	  FROM public.boletos WHERE numero_boleto BETWEEN 1 AND s.total_tickets;

	RETURN jsonb_build_object(
		'is_published', s.is_published,
		'ticket_price', CASE WHEN s.is_published THEN s.ticket_price ELSE NULL END,
		'currency', s.currency,
		'total_tickets', CASE WHEN s.is_published THEN s.total_tickets ELSE 0 END,
		'draw_date', CASE WHEN s.is_published THEN s.draw_date ELSE NULL END,
		'bank_name', CASE WHEN s.is_published THEN s.bank_name ELSE '' END,
		'account_type', CASE WHEN s.is_published THEN s.account_type ELSE '' END,
		'account_number', CASE WHEN s.is_published THEN s.account_number ELSE '' END,
		'account_holder', CASE WHEN s.is_published THEN s.account_holder ELSE '' END,
		'whatsapp', CASE WHEN s.is_published THEN s.whatsapp ELSE '' END,
		'contact_email', CASE WHEN s.is_published THEN s.contact_email ELSE '' END,
		'sold', coalesce(v_sold, 0),
		'reserved', coalesce(v_reserved, 0)
	);
END;
$$;

CREATE OR REPLACE FUNCTION public.rifa_public_tickets(p_page integer DEFAULT 1, p_page_size integer DEFAULT 200)
RETURNS TABLE(numero_boleto integer, estado text)
LANGUAGE plpgsql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE v_total integer;
BEGIN
	IF p_page < 1 OR p_page_size < 1 OR p_page_size > 500 THEN
		RAISE EXCEPTION 'Página inválida.';
	END IF;
	SELECT total_tickets INTO v_total FROM public.rifa_settings WHERE id = true AND is_published;
	IF NOT FOUND THEN RAISE EXCEPTION 'La rifa aún no está publicada.'; END IF;

	RETURN QUERY
	SELECT sequence.numero::integer, CASE
		WHEN b.estado = 'pagado' THEN 'pagado'
		WHEN b.estado = 'reservado' THEN 'reservado'
		ELSE 'disponible'
	END::text
	FROM generate_series((p_page - 1) * p_page_size + 1,
						 least(p_page * p_page_size, v_total)) AS sequence(numero)
	LEFT JOIN public.boletos b ON b.numero_boleto = sequence.numero
		AND b.estado IN ('reservado', 'pagado')
	ORDER BY sequence.numero;
END;
$$;

CREATE OR REPLACE FUNCTION public.reservar_boleto(
	p_nombre_completo text,
	p_cedula text,
	p_direccion text,
	p_pais text,
	p_telefono_principal text,
	p_telefono_secundario text,
	p_correo text,
	p_numero_boleto integer
)
RETURNS uuid
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
	s public.rifa_settings%ROWTYPE;
	v_comprador_id uuid;
	v_boleto_id uuid;
BEGIN
	SELECT * INTO s FROM public.rifa_settings WHERE id = true AND is_published FOR SHARE;
	IF NOT FOUND THEN RAISE EXCEPTION 'La rifa no está abierta para reservas.'; END IF;

	IF length(trim(coalesce(p_nombre_completo, ''))) NOT BETWEEN 2 AND 160
	   OR length(trim(coalesce(p_cedula, ''))) NOT BETWEEN 3 AND 32
	   OR length(trim(coalesce(p_direccion, ''))) NOT BETWEEN 5 AND 500
	   OR length(trim(coalesce(p_pais, ''))) NOT BETWEEN 2 AND 80
	   OR length(trim(coalesce(p_telefono_principal, ''))) NOT BETWEEN 5 AND 32
	   OR length(coalesce(p_telefono_secundario, '')) > 32
	   OR length(coalesce(p_correo, '')) > 254
	   OR p_numero_boleto IS NULL
	   OR p_numero_boleto < 1 OR p_numero_boleto > s.total_tickets THEN
		RAISE EXCEPTION 'Verifica los datos requeridos y el número de boleto.';
	END IF;

	PERFORM pg_advisory_xact_lock(820291, p_numero_boleto);
	IF EXISTS (SELECT 1 FROM public.boletos WHERE numero_boleto = p_numero_boleto AND estado IN ('reservado', 'pagado')) THEN
		RAISE EXCEPTION 'Este número está siendo procesado por otro participante. Elige otro número.';
	END IF;

	INSERT INTO public.compradores (
		nombre_completo, cedula, direccion, pais, telefono_principal,
		telefono_secundario, correo
	) VALUES (
		trim(p_nombre_completo), trim(p_cedula), trim(p_direccion), trim(p_pais),
		trim(p_telefono_principal), coalesce(trim(p_telefono_secundario), ''),
		coalesce(trim(p_correo), '')
	) RETURNING id INTO v_comprador_id;

	INSERT INTO public.boletos (comprador_id, numero_boleto, estado, metodo_pago)
	VALUES (v_comprador_id, p_numero_boleto, 'reservado', 'transferencia')
	RETURNING id INTO v_boleto_id;

	RETURN v_boleto_id;
EXCEPTION
	WHEN unique_violation THEN
		RAISE EXCEPTION 'Este número está siendo procesado por otro participante. Elige otro número.';
END;
$$;

CREATE OR REPLACE FUNCTION public.reservar_boleto(
	p_nombre_completo text,
	p_cedula text,
	p_direccion text,
	p_pais text,
	p_telefono_principal text,
	p_telefono_secundario text,
	p_correo text,
	p_modo text,
	p_cantidad integer,
	p_numeros integer[] DEFAULT ARRAY[]::integer[]
)
RETURNS jsonb
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
	s public.rifa_settings%ROWTYPE;
	v_comprador_id uuid;
	v_boleto_id uuid;
	v_numero integer;
	v_offset integer;
	v_start integer;
	v_available integer;
	v_seleccion integer[] := ARRAY[]::integer[];
	v_ids uuid[] := ARRAY[]::uuid[];
	v_total numeric;
BEGIN
	SELECT * INTO s FROM public.rifa_settings WHERE id = true AND is_published FOR SHARE;
	IF NOT FOUND THEN RAISE EXCEPTION 'La rifa no está abierta para reservas.'; END IF;
	IF p_cantidad IS NULL OR p_cantidad NOT BETWEEN 1 AND 100
	   OR p_modo IS NULL OR p_modo NOT IN ('automatic', 'manual') THEN
		RAISE EXCEPTION 'La cantidad o modalidad de selección no es válida.';
	END IF;
	IF length(trim(coalesce(p_nombre_completo, ''))) NOT BETWEEN 2 AND 160
	   OR length(trim(coalesce(p_cedula, ''))) NOT BETWEEN 3 AND 32
	   OR length(trim(coalesce(p_direccion, ''))) NOT BETWEEN 5 AND 500
	   OR length(trim(coalesce(p_pais, ''))) NOT BETWEEN 2 AND 80
	   OR length(trim(coalesce(p_telefono_principal, ''))) NOT BETWEEN 5 AND 32
	   OR length(coalesce(p_telefono_secundario, '')) > 32
	   OR length(coalesce(p_correo, '')) > 254 THEN
		RAISE EXCEPTION 'Verifica los datos requeridos del participante.';
	END IF;

	IF p_modo = 'manual' THEN
		IF coalesce(cardinality(p_numeros), 0) <> p_cantidad
		   OR (SELECT count(DISTINCT input.numero) FROM unnest(p_numeros) AS input(numero)) <> p_cantidad
		   OR EXISTS (SELECT 1 FROM unnest(p_numeros) AS input(numero) WHERE input.numero < 1 OR input.numero > s.total_tickets) THEN
			RAISE EXCEPTION 'La selección manual no es válida.';
		END IF;
		SELECT array_agg(input.numero ORDER BY input.numero) INTO v_seleccion
		FROM unnest(p_numeros) AS input(numero);
	ELSE
		IF coalesce(cardinality(p_numeros), 0) <> 0 THEN
			RAISE EXCEPTION 'Envía números solo para la selección manual.';
		END IF;
		SELECT (s.total_tickets - count(*))::integer INTO v_available
		FROM public.boletos
		WHERE numero_boleto BETWEEN 1 AND s.total_tickets AND estado IN ('reservado', 'pagado');
		IF v_available < p_cantidad THEN
			RAISE EXCEPTION 'No hay suficientes boletos disponibles para esa cantidad.';
		END IF;
		v_start := floor(random() * s.total_tickets)::integer + 1;
		FOR v_offset IN 0..(s.total_tickets - 1) LOOP
			v_numero := ((v_start - 1 + v_offset) % s.total_tickets) + 1;
			IF NOT EXISTS (SELECT 1 FROM public.boletos WHERE numero_boleto = v_numero AND estado IN ('reservado', 'pagado')) THEN
				v_seleccion := array_append(v_seleccion, v_numero);
				EXIT WHEN cardinality(v_seleccion) = p_cantidad;
			END IF;
		END LOOP;
		IF cardinality(v_seleccion) <> p_cantidad THEN
			RAISE EXCEPTION 'No hay suficientes boletos disponibles para esa cantidad.';
		END IF;
	END IF;

	SELECT array_agg(input.numero ORDER BY input.numero) INTO v_seleccion
	FROM unnest(v_seleccion) AS input(numero);
	FOREACH v_numero IN ARRAY v_seleccion LOOP
		PERFORM pg_advisory_xact_lock(820291, v_numero);
		IF EXISTS (SELECT 1 FROM public.boletos WHERE numero_boleto = v_numero AND estado IN ('reservado', 'pagado')) THEN
			RAISE EXCEPTION 'Uno de los números se acaba de reservar. Actualiza la cuadrícula e inténtalo de nuevo.';
		END IF;
	END LOOP;

	INSERT INTO public.compradores (
		nombre_completo, cedula, direccion, pais, telefono_principal,
		telefono_secundario, correo
	) VALUES (
		trim(p_nombre_completo), trim(p_cedula), trim(p_direccion), trim(p_pais),
		trim(p_telefono_principal), coalesce(trim(p_telefono_secundario), ''),
		coalesce(trim(p_correo), '')
	) RETURNING id INTO v_comprador_id;

	FOREACH v_numero IN ARRAY v_seleccion LOOP
		INSERT INTO public.boletos (comprador_id, numero_boleto, estado, metodo_pago)
		VALUES (v_comprador_id, v_numero, 'reservado', 'transferencia')
		RETURNING id INTO v_boleto_id;
		v_ids := array_append(v_ids, v_boleto_id);
	END LOOP;

	v_total := s.ticket_price * p_cantidad;
	RETURN jsonb_build_object(
		'comprador_id', v_comprador_id,
		'boleto_ids', v_ids,
		'ticket_numbers', v_seleccion,
		'total_amount', v_total,
		'currency', s.currency
	);
EXCEPTION
	WHEN unique_violation THEN
		RAISE EXCEPTION 'Uno de los números está siendo procesado por otro participante. Actualiza la cuadrícula e inténtalo de nuevo.';
END;
$$;

CREATE OR REPLACE FUNCTION public.rifa_admin_guard()
RETURNS void
LANGUAGE plpgsql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
	IF auth.uid() IS NULL OR NOT public.rifa_es_admin() THEN
		RAISE EXCEPTION 'Acceso de administrador requerido.' USING ERRCODE = '42501';
	END IF;
END;
$$;

CREATE OR REPLACE FUNCTION public.rifa_admin_get_settings()
RETURNS jsonb
LANGUAGE plpgsql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
	PERFORM public.rifa_admin_guard();
	RETURN (SELECT to_jsonb(s) FROM public.rifa_settings s WHERE id = true);
END;
$$;

CREATE OR REPLACE FUNCTION public.rifa_admin_save_settings(
	p_is_published boolean,
	p_ticket_price numeric,
	p_currency text,
	p_total_tickets integer,
	p_draw_date timestamptz,
	p_bank_name text,
	p_account_type text,
	p_account_number text,
	p_account_holder text,
	p_whatsapp text,
	p_contact_email text
)
RETURNS void
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE s public.rifa_settings%ROWTYPE;
BEGIN
	PERFORM public.rifa_admin_guard();
	SELECT * INTO s FROM public.rifa_settings WHERE id = true FOR UPDATE;
	IF NOT FOUND THEN RAISE EXCEPTION 'La configuración de la rifa no existe.'; END IF;
	IF p_is_published IS NULL OR p_ticket_price IS NULL OR p_ticket_price < 0
	   OR p_total_tickets IS NULL OR p_total_tickets NOT BETWEEN 1 AND 1000000
	   OR p_currency IS NULL OR p_currency NOT IN ('DOP', 'USD')
	   OR length(coalesce(p_bank_name, '')) > 120
	   OR length(coalesce(p_account_type, '')) > 80
	   OR length(coalesce(p_account_number, '')) > 80
	   OR length(coalesce(p_account_holder, '')) > 160
	   OR length(coalesce(p_whatsapp, '')) > 32
	   OR length(coalesce(p_contact_email, '')) > 254 THEN
		RAISE EXCEPTION 'La configuración contiene valores inválidos.';
	END IF;
	IF p_is_published AND (p_ticket_price <= 0 OR p_draw_date IS NULL OR p_draw_date <= now()
	   OR nullif(trim(p_bank_name), '') IS NULL
	   OR nullif(trim(p_account_type), '') IS NULL
	   OR nullif(trim(p_account_number), '') IS NULL
	   OR nullif(trim(p_account_holder), '') IS NULL) THEN
		RAISE EXCEPTION 'Para publicar, completa precio, sorteo y datos bancarios.';
	END IF;

	IF EXISTS (
		SELECT 1 FROM public.boletos
		WHERE estado IN ('reservado', 'pagado') AND numero_boleto > p_total_tickets
	) THEN
		RAISE EXCEPTION 'No puedes reducir el total por debajo de un boleto reservado o pagado.';
	END IF;

	UPDATE public.rifa_settings SET
		is_published = p_is_published, ticket_price = p_ticket_price,
		currency = p_currency, total_tickets = p_total_tickets,
		draw_date = p_draw_date, bank_name = trim(coalesce(p_bank_name, '')),
		account_type = trim(coalesce(p_account_type, '')),
		account_number = trim(coalesce(p_account_number, '')),
		account_holder = trim(coalesce(p_account_holder, '')),
		whatsapp = trim(coalesce(p_whatsapp, '')),
		contact_email = trim(coalesce(p_contact_email, '')),
		updated_at = now()
	WHERE id = true;
END;
$$;

CREATE OR REPLACE FUNCTION public.rifa_admin_list_tickets()
RETURNS TABLE(
	boleto_id uuid, comprador_id uuid, nombre_completo text, cedula text,
	direccion text, pais text, telefono_principal text, telefono_secundario text,
	correo text, numero_boleto integer, estado text, metodo_pago text, created_at timestamptz
)
LANGUAGE plpgsql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
	PERFORM public.rifa_admin_guard();
	RETURN QUERY
	SELECT b.id, c.id, c.nombre_completo, c.cedula, c.direccion, c.pais,
		   c.telefono_principal, c.telefono_secundario, c.correo,
		   b.numero_boleto, b.estado, b.metodo_pago, b.created_at
	FROM public.boletos b JOIN public.compradores c ON c.id = b.comprador_id
	ORDER BY b.created_at DESC, b.numero_boleto;
END;
$$;

CREATE OR REPLACE FUNCTION public.rifa_admin_confirm_transfer(p_boleto_id uuid)
RETURNS void
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE v_id uuid;
BEGIN
	PERFORM public.rifa_admin_guard();
	UPDATE public.boletos SET estado = 'pagado'
	WHERE id = p_boleto_id AND estado = 'reservado' AND metodo_pago = 'transferencia'
	RETURNING id INTO v_id;
	IF NOT FOUND THEN RAISE EXCEPTION 'El boleto no está reservado o ya fue procesado.'; END IF;
END;
$$;

CREATE OR REPLACE FUNCTION public.rifa_admin_cancel_ticket(p_boleto_id uuid)
RETURNS void
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE v_id uuid;
BEGIN
	PERFORM public.rifa_admin_guard();
	UPDATE public.boletos SET estado = 'cancelado'
	WHERE id = p_boleto_id AND estado = 'reservado'
	RETURNING id INTO v_id;
	IF NOT FOUND THEN RAISE EXCEPTION 'El boleto no está reservado o ya fue procesado.'; END IF;
END;
$$;

REVOKE ALL ON FUNCTION public.rifa_es_admin() FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION public.rifa_admin_guard() FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION public.rifa_public_info() FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION public.rifa_public_tickets(integer, integer) FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION public.reservar_boleto(text, text, text, text, text, text, text, integer) FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION public.reservar_boleto(text, text, text, text, text, text, text, text, integer, integer[]) FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION public.rifa_admin_get_settings() FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION public.rifa_admin_save_settings(boolean, numeric, text, integer, timestamptz, text, text, text, text, text, text) FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION public.rifa_admin_list_tickets() FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION public.rifa_admin_confirm_transfer(uuid) FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION public.rifa_admin_cancel_ticket(uuid) FROM PUBLIC, anon, authenticated;

GRANT EXECUTE ON FUNCTION public.rifa_public_info() TO anon, authenticated;
GRANT EXECUTE ON FUNCTION public.rifa_public_tickets(integer, integer) TO anon, authenticated;
GRANT EXECUTE ON FUNCTION public.reservar_boleto(text, text, text, text, text, text, text, integer) TO anon, authenticated;
GRANT EXECUTE ON FUNCTION public.reservar_boleto(text, text, text, text, text, text, text, text, integer, integer[]) TO anon, authenticated;
GRANT EXECUTE ON FUNCTION public.rifa_es_admin() TO authenticated;
GRANT EXECUTE ON FUNCTION public.rifa_admin_get_settings() TO authenticated;
GRANT EXECUTE ON FUNCTION public.rifa_admin_save_settings(boolean, numeric, text, integer, timestamptz, text, text, text, text, text, text) TO authenticated;
GRANT EXECUTE ON FUNCTION public.rifa_admin_list_tickets() TO authenticated;
GRANT EXECUTE ON FUNCTION public.rifa_admin_confirm_transfer(uuid) TO authenticated;
GRANT EXECUTE ON FUNCTION public.rifa_admin_cancel_ticket(uuid) TO authenticated;

NOTIFY pgrst, 'reload schema';
COMMIT;

-- Para autorizar un administrador, guarda su UUID de Supabase Auth en admin_uid.
-- La fila debe cumplir también el esquema de id existente en este proyecto.
-- No insertes contraseñas ni claves secretas en esta base o en el frontend.
