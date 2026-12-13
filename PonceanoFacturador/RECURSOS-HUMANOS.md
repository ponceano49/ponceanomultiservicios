# Recursos humanos — fichas y asistencia

El menú Recursos humanos permite registrar y mantener fichas de empleados aisladas por cuenta: datos personales, cédula dominicana, datos laborales, sueldo base, tipo de contrato, estado, ARS/AFP, afiliación de seguridad social e indicador de sujeción a ISR. La cédula debe tener 11 dígitos y no puede repetirse dentro de la misma cuenta.

Se pueden adjuntar contratos, cédula y certificaciones en PDF, JPG, PNG, DOC o DOCX, hasta 15 MB cada archivo. Los adjuntos se copian al almacenamiento privado de la aplicación con nombres internos aleatorios; la ficha solo expone las acciones para abrir o quitar cada documento.

La asistencia permite establecer un horario semanal por empleado, registrar entrada y salida, anotar ausencias, permisos y vacaciones por día, y consultar registros por período y departamento. La tardanza, las horas trabajadas y el tiempo que excede la jornada configurada son datos de control; no constituyen una determinación de horas extra pagaderas según la ley.

## Ficha ampliada del empleado

La ficha conserva los datos personales y laborales previos y añade:

- Fecha de nacimiento, estado civil, grupo sanguíneo y personas a cargo.
- Nombre, parentesco y teléfono del contacto de emergencia.
- Fecha de salida opcional, tipo de contrato, régimen de pago, banco y número de cuenta bancaria.
- Nombre y número de afiliación AFP; nombre y número de afiliación SFS.
- Observaciones internas de texto amplio.

Los empleados existentes reciben valores predeterminados durante la migración SQLite. Los campos desconocidos quedan vacíos o con el régimen predeterminado Mensual. Las fechas de salida pueden eliminarse si el empleado sigue activo.

Los documentos adjuntos aceptan una categoría: Cédula anverso, Cédula reverso, Contrato, Certificación bancaria, Certificado de salud, Currículum u Otros documentos. La categoría se guarda junto al archivo y se muestra en la ficha.

## Nómina básica

La pantalla Nómina permite configurar, por cuenta, los parámetros predeterminados proporcionados para la República Dominicana, calcular un período para un empleado activo y guardar un recibo con desglose. La configuración se guarda separadamente por cuenta. El recibo puede compartirse como PDF y consultarse en el historial; guardarlo no certifica que el pago se haya realizado. Los cálculos son independientes y todavía no generan asientos contables, reportes fiscales ni archivos para TSS, AFP, ARS o DGII.

### Fórmulas implementadas

- Sueldo proporcional: sueldo mensual ÷ 30 × días pagados (de 0 a 30). Se compara con el salario mínimo de la categoría seleccionada, proporcional a los días pagados.
- Valor hora ordinaria: sueldo mensual ÷ 23.83 ÷ 8, con días laborales mensuales y horas diarias editables.
- Hora extra ordinaria: valor hora × horas × (1 + recargo configurado; predeterminado 35%). Hora extra feriado: valor hora × horas × (1 + recargo configurado; predeterminado 100%).
- Recargo nocturno: valor hora × horas nocturnas × porcentaje configurado (predeterminado 15%). Los tipos de hora se capturan por separado; el sistema no combina recargos ni evita que la misma hora sea ingresada en más de una categoría.
- Total bruto: sueldo proporcional + pagos de horas + bonificaciones + comisiones + incentivos.
- Base de cotización: mínimo entre el bruto del período y el tope mensual configurado. SFS y AFP del empleado y empleador se calculan sobre esa base con sus tasas editables; INFOTEP se calcula sobre el bruto sin aplicar el tope.
- Base ISR: máximo entre cero y bruto menos SFS y AFP del empleado. La retención usa la tabla progresiva mensual configurable: 0% hasta el primer límite; en los tramos siguientes aplica la tasa marginal correspondiente y la base fija configurada.
- Neto a pagar: bruto menos SFS, AFP e ISR del empleado, préstamos, adelantos y otras deducciones. Se rechazan deducciones que excedan el bruto.
- Costo patronal informativo: bruto + SFS patronal + AFP patronal + INFOTEP.
- Vacaciones acumuladas informativas: días configurados por mes × días pagados ÷ 30 (predeterminado 1.25 días por mes). Regalía informativa: bruto ÷ 12 (divisor editable). Ninguna de estas provisiones se suma al neto del período.

Los valores iniciales (salarios mínimos, tasas, topes, tramos ISR, recargos y prestaciones) son los datos suministrados para esta implementación, editables en Configuración de nómina; no constituyen una certificación de vigencia ni asesoría legal o fiscal. Deben revisarse con un profesional y las fuentes oficiales antes de usar recibos para pagos o declaraciones reales. Aunque se guardan parámetros editables de cesantía y preaviso, su cálculo y las liquidaciones aún no están implementados. Tampoco se calculan ausencias, vacaciones disfrutadas ni ISR anualizado.

Se mantienen las limitaciones previas: los turnos que cruzan medianoche no están contemplados y los respaldos SQLite existentes no incluyen automáticamente los archivos adjuntos.
