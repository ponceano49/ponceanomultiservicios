create extension if not exists pgcrypto with schema extensions;

create table if not exists public.rifa_admins (
  user_id uuid primary key references auth.users(id) on delete cascade,
  created_at timestamptz not null default now()
);

create or replace function public.is_rifa_admin()
returns boolean language sql stable security definer
set search_path = public, pg_temp
as $$ select exists (select 1 from public.rifa_admins where user_id = auth.uid()) $$;

create table if not exists public.rifa_settings (
  id boolean primary key default true check (id),
  raffle_status text not null default 'setup' check (raffle_status in ('setup','active','closed','drawn','cancelled')),
  vehicle_description text not null default '',
  unit_price numeric(12,2) not null default 1 check (unit_price > 0),
  currency text not null default 'USD' check (currency in ('USD','DOP')),
  total_tickets integer not null default 100 check (total_tickets between 1 and 1000000),
  minimum_percent integer not null default 70 check (minimum_percent between 1 and 100),
  sales_deadline timestamptz not null default (now() + interval '30 days'),
  draw_date timestamptz not null default (now() + interval '60 days'),
  transfer_hold_hours integer not null default 24 check (transfer_hold_hours between 1 and 720),
  bank_name text not null default '',
  account_type text not null default '',
  account_number text not null default '',
  account_holder text not null default '',
  whatsapp text not null default '',
  contact_email text not null default '',
  timezone text not null default 'America/Santo_Domingo',
  deadline_extended_from timestamptz,
  updated_at timestamptz not null default now()
);
insert into public.rifa_settings (id) values (true) on conflict (id) do nothing;

create table if not exists public.rifa_participants (
  id uuid primary key default gen_random_uuid(),
  full_name text not null check (length(full_name) between 2 and 160),
  identity_number text not null check (length(identity_number) between 3 and 32),
  address text not null check (length(address) between 5 and 500),
  country text not null check (length(country) between 2 and 80),
  phone text not null check (length(phone) between 5 and 32),
  secondary_phone text not null default '' check (length(secondary_phone) <= 32),
  email text not null default '' check (length(email) <= 254),
  created_at timestamptz not null default now()
);

create table if not exists public.rifa_reservations (
  id uuid primary key default gen_random_uuid(),
  participant_id uuid not null references public.rifa_participants(id),
  payment_method text not null check (payment_method in ('paypal','transfer')),
  status text not null default 'pending' check (status in ('pending','confirmed','expired','released')),
  token_hash bytea not null,
  paypal_order_id text unique,
  expires_at timestamptz not null,
  created_at timestamptz not null default now(),
  confirmed_at timestamptz
);

alter table public.rifa_reservations add column if not exists paypal_capture_started_at timestamptz;

create table if not exists public.rifa_tickets (
  ticket_number integer primary key check (ticket_number > 0),
  reservation_id uuid references public.rifa_reservations(id),
  status text not null default 'available' check (status in ('available','reserved','confirmed')),
  updated_at timestamptz not null default now(),
  check ((status = 'available' and reservation_id is null) or (status <> 'available' and reservation_id is not null))
);

create table if not exists public.rifa_photos (
  id uuid primary key default gen_random_uuid(),
  title text not null check (length(title) between 1 and 100),
  object_path text not null unique,
  display_order integer not null default 0,
  created_at timestamptz not null default now()
);

create table if not exists public.rifa_draws (
  id boolean primary key default true check (id),
  ticket_number integer not null references public.rifa_tickets(ticket_number),
  participant_id uuid not null references public.rifa_participants(id),
  drawn_at timestamptz not null default now(),
  participant_count integer not null check (participant_count > 0),
  confirmed_ticket_count integer not null check (confirmed_ticket_count > 0),
  created_by uuid not null
);

create index if not exists rifa_tickets_status_num_idx on public.rifa_tickets(status, ticket_number);
create index if not exists rifa_reservations_pending_expiry_idx on public.rifa_reservations(status, expires_at);
create index if not exists rifa_reservations_participant_idx on public.rifa_reservations(participant_id);

alter table public.rifa_settings enable row level security;
alter table public.rifa_admins enable row level security;
alter table public.rifa_participants enable row level security;
alter table public.rifa_reservations enable row level security;
alter table public.rifa_tickets enable row level security;
alter table public.rifa_photos enable row level security;
alter table public.rifa_draws enable row level security;

drop policy if exists rifa_settings_public_read on public.rifa_settings;
create policy rifa_settings_public_read on public.rifa_settings for select to anon, authenticated using (true);
drop policy if exists rifa_settings_admin_write on public.rifa_settings;
create policy rifa_settings_admin_write on public.rifa_settings for all to authenticated using (public.is_rifa_admin()) with check (public.is_rifa_admin());
drop policy if exists rifa_admins_self_read on public.rifa_admins;
create policy rifa_admins_self_read on public.rifa_admins for select to authenticated using (user_id = auth.uid());
drop policy if exists rifa_participants_admin_all on public.rifa_participants;
create policy rifa_participants_admin_all on public.rifa_participants for all to authenticated using (public.is_rifa_admin()) with check (public.is_rifa_admin());
drop policy if exists rifa_reservations_admin_all on public.rifa_reservations;
create policy rifa_reservations_admin_all on public.rifa_reservations for all to authenticated using (public.is_rifa_admin()) with check (public.is_rifa_admin());
drop policy if exists rifa_tickets_admin_all on public.rifa_tickets;
create policy rifa_tickets_admin_all on public.rifa_tickets for all to authenticated using (public.is_rifa_admin()) with check (public.is_rifa_admin());
drop policy if exists rifa_photos_public_read on public.rifa_photos;
create policy rifa_photos_public_read on public.rifa_photos for select to anon, authenticated using (true);
drop policy if exists rifa_photos_admin_write on public.rifa_photos;
create policy rifa_photos_admin_write on public.rifa_photos for all to authenticated using (public.is_rifa_admin()) with check (public.is_rifa_admin());
drop policy if exists rifa_draws_public_read on public.rifa_draws;
create policy rifa_draws_public_read on public.rifa_draws for select to anon, authenticated using (true);
drop policy if exists rifa_draws_no_client_write on public.rifa_draws;
create policy rifa_draws_no_client_write on public.rifa_draws for all to anon, authenticated using (false) with check (false);

grant select on public.rifa_settings, public.rifa_photos, public.rifa_draws to anon, authenticated;
grant select, insert, update, delete on public.rifa_admins, public.rifa_participants, public.rifa_reservations, public.rifa_tickets to authenticated;
grant select, insert, update, delete on public.rifa_photos, public.rifa_settings to authenticated;

drop function if exists public.get_public_rifa();
create function public.get_public_rifa()
returns jsonb language plpgsql stable security definer
set search_path = public, pg_temp
as $$
declare s public.rifa_settings%rowtype; sold integer; reserved integer; winner jsonb;
begin
  select * into s from public.rifa_settings where id = true;
  select count(*) into sold from public.rifa_tickets where status = 'confirmed';
  select count(*) into reserved from public.rifa_tickets where status = 'reserved';
  select jsonb_build_object('ticket_number', d.ticket_number, 'winner_name', p.full_name,
	'drawn_at', d.drawn_at, 'participant_count', d.participant_count,
	'confirmed_ticket_count', d.confirmed_ticket_count)
  into winner from public.rifa_draws d join public.rifa_participants p on p.id = d.participant_id where d.id = true;
  return jsonb_build_object(
	'status', s.raffle_status, 'description', s.vehicle_description, 'unit_price', s.unit_price,
	'currency', s.currency, 'total_tickets', s.total_tickets, 'minimum_percent', s.minimum_percent,
	'sales_deadline', s.sales_deadline, 'draw_date', s.draw_date, 'bank_name', s.bank_name,
	'account_type', s.account_type, 'account_number', s.account_number, 'account_holder', s.account_holder,
	'whatsapp', s.whatsapp, 'contact_email', s.contact_email, 'timezone', s.timezone,
	'sold', sold, 'reserved', reserved, 'sold_percent', case when s.total_tickets = 0 then 0 else floor(sold::numeric * 100 / s.total_tickets)::integer end,
	'deadline_extended', (s.deadline_extended_from is not null and now() >= s.deadline_extended_from and now() < s.sales_deadline and sold * 100 < s.minimum_percent * s.total_tickets),
	'winner', winner
  );
end;
$$;

drop function if exists public.get_rifa_ticket_page(integer, integer);
create function public.get_rifa_ticket_page(p_page integer default 1, p_page_size integer default 250)
returns table(ticket_number integer, status text)
language plpgsql security definer set search_path = public, pg_temp
as $$
declare v_total integer;
begin
  perform public.expire_rifa_reservations();
  select total_tickets into v_total from public.rifa_settings where id = true;
  if p_page < 1 or p_page_size < 1 or p_page_size > 500 then raise exception 'Página inválida.'; end if;
  return query select t.ticket_number, t.status from public.rifa_tickets t
	where t.ticket_number <= v_total
	order by t.ticket_number limit p_page_size offset (p_page - 1) * p_page_size;
end;
$$;

drop function if exists public.expire_rifa_reservations();
create function public.expire_rifa_reservations()
returns integer language plpgsql security definer set search_path = public, pg_temp
as $$
declare affected integer;
begin
  with expired as (
	update public.rifa_reservations set status = 'expired'
	where status = 'pending' and expires_at <= now() and paypal_capture_started_at is null returning id
  )
  update public.rifa_tickets t set status = 'available', reservation_id = null, updated_at = now()
  from expired e where t.reservation_id = e.id and t.status = 'reserved';
  get diagnostics affected = row_count;
  return affected;
end;
$$;

drop function if exists public.create_rifa_reservation(text,text,text,text,text,text,text,text,integer,integer[],text);
create function public.create_rifa_reservation(
  p_full_name text, p_identity text, p_address text, p_country text, p_phone text,
  p_secondary_phone text, p_email text, p_selection_mode text, p_count integer,
  p_ticket_numbers integer[], p_payment_method text
)
returns jsonb language plpgsql security definer set search_path = public, extensions, pg_temp
as $$
declare s public.rifa_settings%rowtype; p_id uuid; r_id uuid; token text; selected integer[]; requested integer;
begin
  perform public.expire_rifa_reservations();
  select * into s from public.rifa_settings where id = true for update;
  if s.raffle_status <> 'active' or exists (select 1 from public.rifa_draws where id = true) then raise exception 'La rifa no está recibiendo reservas.'; end if;
  if now() >= s.sales_deadline then raise exception 'El plazo de venta terminó; espera a que el administrador publique una extensión.'; end if;
  if length(trim(coalesce(p_full_name,''))) not between 2 and 160 or length(trim(coalesce(p_identity,''))) not between 3 and 32 or
	 length(trim(coalesce(p_address,''))) not between 5 and 500 or length(trim(coalesce(p_country,''))) not between 2 and 80 or
	 length(trim(coalesce(p_phone,''))) not between 5 and 32 or length(coalesce(p_secondary_phone,'')) > 32 or length(coalesce(p_email,'')) > 254 then
	raise exception 'Revisa los datos obligatorios del participante.';
  end if;
  if p_payment_method not in ('paypal','transfer') then raise exception 'Método de pago no válido.'; end if;
  if exists (select 1 from public.rifa_reservations r join public.rifa_participants p on p.id=r.participant_id where r.status='pending' and r.expires_at>now() and p.identity_number=trim(p_identity)) then raise exception 'Ya existe una reserva pendiente para esta cédula. Completa el pago o contacta al administrador.'; end if;
  if p_selection_mode = 'automatic' then
	if p_count is null or p_count < 1 or p_count > 100 then raise exception 'La cantidad de boletos no es válida.'; end if;
	select array_agg(q.ticket_number order by q.ticket_number) into selected from (
	  select t.ticket_number from public.rifa_tickets t where t.status = 'available' and t.ticket_number <= s.total_tickets
	  order by t.ticket_number limit p_count for update skip locked
	) q;
	if coalesce(cardinality(selected),0) <> p_count then raise exception 'No hay suficientes boletos disponibles; actualiza la página e intenta de nuevo.'; end if;
  elsif p_selection_mode = 'manual' then
	requested := coalesce(cardinality(p_ticket_numbers),0);
	if requested < 1 or requested > 100 or (select count(distinct nums.ticket_number) from unnest(p_ticket_numbers) as nums(ticket_number)) <> requested then raise exception 'Selecciona entre 1 y 100 números distintos.'; end if;
	perform 1 from public.rifa_tickets t where t.ticket_number = any(p_ticket_numbers) and t.status = 'available' and t.ticket_number <= s.total_tickets order by t.ticket_number for update;
	if (select count(*) from public.rifa_tickets t where t.ticket_number = any(p_ticket_numbers) and t.status = 'available' and t.ticket_number <= s.total_tickets) <> requested then
	  raise exception 'Este número está siendo procesado por otro participante. Por favor elige otro o intenta más tarde.';
	end if;
	selected := p_ticket_numbers;
  else raise exception 'Tipo de selección inválido.';
  end if;
  insert into public.rifa_participants(full_name, identity_number, address, country, phone, secondary_phone, email)
	values(trim(p_full_name),trim(p_identity),trim(p_address),trim(p_country),trim(p_phone),coalesce(trim(p_secondary_phone),''),coalesce(lower(trim(p_email)),'')) returning id into p_id;
  token := encode(extensions.gen_random_bytes(32),'hex');
  insert into public.rifa_reservations(participant_id,payment_method,token_hash,expires_at)
	values(p_id,p_payment_method,extensions.digest(token,'sha256'),now()+case when p_payment_method='paypal' then interval '15 minutes' else make_interval(hours => s.transfer_hold_hours) end)
	returning id into r_id;
  update public.rifa_tickets set status='reserved', reservation_id=r_id, updated_at=now() where ticket_number=any(selected);
  return jsonb_build_object('reservation_id',r_id,'reservation_token',token,'ticket_numbers',to_jsonb(selected),
	'unit_price',s.unit_price,'currency',s.currency,'total_amount',s.unit_price*cardinality(selected),
	'expires_at',now()+case when p_payment_method='paypal' then interval '15 minutes' else make_interval(hours => s.transfer_hold_hours) end,
	'payment_method',p_payment_method);
end;
$$;

drop function if exists public.admin_save_rifa_settings(jsonb);
create function public.admin_save_rifa_settings(p_values jsonb)
returns void language plpgsql security definer set search_path = public, pg_temp
as $$
declare s public.rifa_settings%rowtype; new_total integer; new_status text;
begin
  if not public.is_rifa_admin() then raise exception 'No autorizado.'; end if;
  select * into s from public.rifa_settings where id=true for update;
  new_total := (p_values->>'total_tickets')::integer;
  new_status := p_values->>'raffle_status';
  if new_total < 1 or new_total > 1000000 then raise exception 'Total de boletos inválido.'; end if;
  if (p_values->>'unit_price')::numeric <= 0 or (p_values->>'minimum_percent')::integer not between 1 and 100 or (p_values->>'transfer_hold_hours')::integer not between 1 and 720 then raise exception 'Precio, porcentaje u horas de reserva no válidos.'; end if;
  if (p_values->>'sales_deadline')::timestamptz <= now() or (p_values->>'draw_date')::timestamptz < (p_values->>'sales_deadline')::timestamptz then raise exception 'Revisa la fecha límite y la fecha del sorteo.'; end if;
  if not exists (select 1 from pg_timezone_names where name = p_values->>'timezone') then raise exception 'La zona horaria no es válida.'; end if;
  if exists(select 1 from public.rifa_tickets where ticket_number > new_total and status <> 'available') then raise exception 'No puedes reducir el total por debajo de números reservados o confirmados.'; end if;
  if s.raffle_status in ('drawn','cancelled') and new_status <> s.raffle_status then raise exception 'La rifa finalizada o cancelada no puede reabrirse.'; end if;
  if new_status not in ('active','closed','cancelled','setup','drawn') then raise exception 'Estado inválido.'; end if;
  update public.rifa_settings set raffle_status=new_status, vehicle_description=left(coalesce(p_values->>'vehicle_description',''),2000),
	unit_price=(p_values->>'unit_price')::numeric, currency=p_values->>'currency', total_tickets=new_total,
	minimum_percent=(p_values->>'minimum_percent')::integer, sales_deadline=(p_values->>'sales_deadline')::timestamptz,
	draw_date=(p_values->>'draw_date')::timestamptz, transfer_hold_hours=(p_values->>'transfer_hold_hours')::integer,
	bank_name=left(coalesce(p_values->>'bank_name',''),120), account_type=left(coalesce(p_values->>'account_type',''),80),
	account_number=left(coalesce(p_values->>'account_number',''),80), account_holder=left(coalesce(p_values->>'account_holder',''),160),
	whatsapp=left(coalesce(p_values->>'whatsapp',''),32), contact_email=left(coalesce(p_values->>'contact_email',''),254),
	timezone=left(coalesce(p_values->>'timezone','America/Santo_Domingo'),80), updated_at=now() where id=true;
  delete from public.rifa_tickets where ticket_number > new_total and status='available';
  insert into public.rifa_tickets(ticket_number) select n from generate_series(1,new_total) n on conflict(ticket_number) do nothing;
end;
$$;

drop function if exists public.admin_extend_rifa_deadline(timestamptz);
create function public.admin_extend_rifa_deadline(p_new_deadline timestamptz)
returns void language plpgsql security definer set search_path=public,pg_temp
as $$
begin
  if not public.is_rifa_admin() then raise exception 'No autorizado.'; end if;
  if p_new_deadline <= now() or p_new_deadline <= coalesce((select sales_deadline from public.rifa_settings where id=true),now()) then raise exception 'La nueva fecha límite debe ser posterior al plazo actual y estar en el futuro.'; end if;
  update public.rifa_settings set deadline_extended_from=sales_deadline, sales_deadline=p_new_deadline, updated_at=now() where id=true and raffle_status='active';
  if not found then raise exception 'No se pudo extender el plazo de una rifa que no está abierta.'; end if;
end;
$$;

drop function if exists public.admin_confirm_rifa_transfer(uuid);
create function public.admin_confirm_rifa_transfer(p_reservation_id uuid)
returns void language plpgsql security definer set search_path=public,pg_temp
as $$
declare r public.rifa_reservations%rowtype;
begin
  if not public.is_rifa_admin() then raise exception 'No autorizado.'; end if;
  perform public.expire_rifa_reservations();
  select * into r from public.rifa_reservations where id=p_reservation_id for update;
  if not found or r.status <> 'pending' or r.payment_method <> 'transfer' or r.expires_at <= now() then raise exception 'La reserva no está pendiente o ya venció.'; end if;
  update public.rifa_reservations set status='confirmed',confirmed_at=now(),paypal_capture_started_at=null where id=r.id;
  update public.rifa_tickets set status='confirmed',updated_at=now() where reservation_id=r.id and status='reserved';
end;
$$;

drop function if exists public.admin_release_rifa_reservation(uuid);
create function public.admin_release_rifa_reservation(p_reservation_id uuid)
returns void language plpgsql security definer set search_path=public,pg_temp
as $$
declare r public.rifa_reservations%rowtype;
begin
  if not public.is_rifa_admin() then raise exception 'No autorizado.'; end if;
  select * into r from public.rifa_reservations where id=p_reservation_id for update;
  if not found or r.status <> 'pending' then raise exception 'La reserva no está pendiente.'; end if;
  update public.rifa_reservations set status='released' where id=r.id;
  update public.rifa_tickets set status='available',reservation_id=null,updated_at=now() where reservation_id=r.id and status='reserved';
end;
$$;

create or replace function public.admin_cancel_rifa()
returns void language plpgsql security definer set search_path=public,pg_temp
as $$
begin
  if not public.is_rifa_admin() then raise exception 'No autorizado.'; end if;
  if exists(select 1 from public.rifa_draws where id=true) then raise exception 'No se puede cancelar después de publicar el sorteo.'; end if;
  if exists(select 1 from public.rifa_reservations where status='pending' and payment_method='paypal' and paypal_order_id is not null) then raise exception 'Hay órdenes PayPal pendientes de verificar. Verifica cada pago y libera o confirma sus reservas antes de cancelar.'; end if;
  update public.rifa_reservations set status='released' where status='pending';
  update public.rifa_tickets set status='available',reservation_id=null,updated_at=now() where status='reserved';
  update public.rifa_settings set raffle_status='cancelled',updated_at=now() where id=true;
end;
$$;

drop function if exists public.admin_perform_rifa_draw();
create function public.admin_perform_rifa_draw()
returns jsonb language plpgsql security definer set search_path=public,pg_temp
as $$
declare s public.rifa_settings%rowtype; chosen record; sold integer; pct integer;
begin
  if not public.is_rifa_admin() then raise exception 'No autorizado.'; end if;
  perform public.expire_rifa_reservations();
  select * into s from public.rifa_settings where id=true for update;
  if exists(select 1 from public.rifa_draws where id=true) then raise exception 'El sorteo ya fue realizado.'; end if;
  if s.raffle_status not in ('active','closed') then raise exception 'La rifa no está en estado válido para sortear.'; end if;
  if now() < s.draw_date then raise exception 'Aún no ha llegado la fecha configurada para el sorteo.'; end if;
  select count(*) into sold from public.rifa_tickets where status='confirmed';
  pct := floor(sold::numeric*100/s.total_tickets)::integer;
  if pct < s.minimum_percent then raise exception 'No se alcanzó la meta mínima de boletos confirmados.'; end if;
  select t.ticket_number, r.participant_id, count(*) over() as total into chosen
  from public.rifa_tickets t join public.rifa_reservations r on r.id=t.reservation_id
  where t.status='confirmed' and r.status='confirmed' order by gen_random_uuid() limit 1;
  if not found then raise exception 'No hay boletos confirmados para el sorteo.'; end if;
  insert into public.rifa_draws(id,ticket_number,participant_id,drawn_at,participant_count,confirmed_ticket_count,created_by)
  values(true,chosen.ticket_number,chosen.participant_id,now(),(select count(distinct r.participant_id) from public.rifa_tickets t join public.rifa_reservations r on r.id=t.reservation_id where t.status='confirmed'),sold,auth.uid());
  update public.rifa_settings set raffle_status='drawn',updated_at=now() where id=true;
  return (select public.get_public_rifa());
end;
$$;

create or replace function public.prevent_rifa_draw_mutation()
returns trigger language plpgsql set search_path=public,pg_temp as $$
begin raise exception 'El resultado publicado del sorteo es inmutable.'; end; $$;
drop trigger if exists rifa_draw_immutable on public.rifa_draws;
create trigger rifa_draw_immutable before update or delete on public.rifa_draws for each row execute function public.prevent_rifa_draw_mutation();

drop function if exists public.finalize_paypal_rifa_reservation(uuid,text);
create function public.finalize_paypal_rifa_reservation(p_reservation_id uuid,p_order_id text)
returns void language plpgsql security definer set search_path=public,pg_temp
as $$
declare r public.rifa_reservations%rowtype;
begin
  select * into r from public.rifa_reservations where id=p_reservation_id for update;
  if not found or r.payment_method <> 'paypal' or r.paypal_order_id <> p_order_id then raise exception 'Orden de PayPal no asociada a esta reserva.'; end if;
  if r.status='confirmed' then return; end if;
  if r.status <> 'pending' then raise exception 'La reserva ya no está pendiente.'; end if;
  update public.rifa_reservations set status='confirmed',confirmed_at=now(),paypal_capture_started_at=null where id=r.id;
  update public.rifa_tickets set status='confirmed',updated_at=now() where reservation_id=r.id and status='reserved';
end;
$$;

revoke all on function public.get_public_rifa() from public;
revoke all on function public.is_rifa_admin() from public, anon, authenticated;
revoke all on function public.expire_rifa_reservations() from public, anon, authenticated;
revoke all on function public.prevent_rifa_draw_mutation() from public, anon, authenticated;
grant execute on function public.is_rifa_admin() to authenticated;
grant execute on function public.expire_rifa_reservations() to service_role;
revoke all on function public.get_rifa_ticket_page(integer,integer) from public;
revoke all on function public.create_rifa_reservation(text,text,text,text,text,text,text,text,integer,integer[],text) from public;
revoke all on function public.admin_save_rifa_settings(jsonb) from public;
revoke all on function public.admin_extend_rifa_deadline(timestamptz) from public;
revoke all on function public.admin_confirm_rifa_transfer(uuid) from public;
revoke all on function public.admin_release_rifa_reservation(uuid) from public;
revoke all on function public.admin_perform_rifa_draw() from public;
revoke all on function public.admin_cancel_rifa() from public;
revoke all on function public.finalize_paypal_rifa_reservation(uuid,text) from public;
grant execute on function public.get_public_rifa(), public.get_rifa_ticket_page(integer,integer) to anon, authenticated;
grant execute on function public.create_rifa_reservation(text,text,text,text,text,text,text,text,integer,integer[],text) to anon, authenticated;
grant execute on function public.admin_save_rifa_settings(jsonb), public.admin_extend_rifa_deadline(timestamptz), public.admin_confirm_rifa_transfer(uuid), public.admin_release_rifa_reservation(uuid), public.admin_perform_rifa_draw(), public.admin_cancel_rifa() to authenticated;
grant execute on function public.finalize_paypal_rifa_reservation(uuid,text) to service_role;

insert into storage.buckets(id,name,public,file_size_limit,allowed_mime_types)
values('rifa-photos','rifa-photos',true,5242880,array['image/jpeg','image/png','image/webp'])
on conflict(id) do update set public=true,file_size_limit=5242880,allowed_mime_types=array['image/jpeg','image/png','image/webp'];
drop policy if exists rifa_photo_public_read on storage.objects;
create policy rifa_photo_public_read on storage.objects for select to anon,authenticated using(bucket_id='rifa-photos');
drop policy if exists rifa_photo_admin_insert on storage.objects;
create policy rifa_photo_admin_insert on storage.objects for insert to authenticated with check(bucket_id='rifa-photos' and public.is_rifa_admin());
drop policy if exists rifa_photo_admin_update on storage.objects;
create policy rifa_photo_admin_update on storage.objects for update to authenticated using(bucket_id='rifa-photos' and public.is_rifa_admin()) with check(bucket_id='rifa-photos' and public.is_rifa_admin());
drop policy if exists rifa_photo_admin_delete on storage.objects;
create policy rifa_photo_admin_delete on storage.objects for delete to authenticated using(bucket_id='rifa-photos' and public.is_rifa_admin());

-- Run once to schedule automatic release of expired holds; requires pg_cron enabled in the Supabase project.
create extension if not exists pg_cron with schema pg_catalog;
select cron.unschedule(jobid) from cron.job where jobname='expire-rifa-holds';
select cron.schedule('expire-rifa-holds','*/5 * * * *','select public.expire_rifa_reservations();');
