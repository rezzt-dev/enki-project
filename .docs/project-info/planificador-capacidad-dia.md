# Planificador de capacidad del día (FC-12)

El calendario amplía «Sin programar» con un bloque de capacidad para la fecha seleccionada en el mini-calendario. Las cabeceras de Día y Semana muestran también su balance. No necesita IA ni un servicio nuevo de red.

## Balance

- La capacidad es la diferencia entre el inicio y el fin del horario laboral existente.
- La carga suma los minutos de los bloques pendientes dentro de ese horario y la estimación de las tareas sin hora de ese día. Sin duración se usa el valor configurado. Las aperturas de tarjetas con intervalo de fechas no cuentan como una segunda tarea.
- Los minutos sin bloques horarios salen de fusionar los intervalos ocupados: dos reuniones simultáneas no reducen dos veces el hueco disponible, pero suman carga y generan un aviso de solapamiento. Las tareas sin hora cuentan como carga pendiente de colocar, no como una reserva de tiempo.
- Se incluyen todas las capas, también las ocultas y las ocurrencias futuras de recurrencias. Los eventos externos con hora ocupan tiempo; los de día completo se tratan como fechas señaladas. Los elementos completados no añaden carga pendiente.
- Los fines de semana y festivos mantienen el horario configurado cuando se eligen expresamente. Ocultarlos en la rejilla no modifica la capacidad de otras fechas ni reprograma nada.

## Propuesta y aceptación

«Proponer plan» utiliza las tareas pendientes sin hora de la fecha elegida y los elementos pendientes del panel «Sin programar», respetando las capas y los filtros secundarios del calendario en ambos grupos. No incorpora los vencimientos de otras fechas ni las tarjetas terminadas o con bloqueos activos. Las ocurrencias fantasma reservan su franja, pero no se convierten en tareas nuevas.

El orden es prioridad descendente, vencimiento, duración ascendente e identificador como desempate estable. Se busca el primer hueco completo en horario laboral; no se dividen tareas ni se mueven bloques existentes. Para hoy se excluye el tiempo pasado y se redondean los comienzos hacia delante a cinco minutos. No se proponen horas inexistentes o ambiguas ni franjas que crucen un cambio de offset horario. Si no cabe una tarea se intenta colocar las siguientes; el resumen indica cuántas han quedado fuera.

La vista previa no guarda cambios. Se pueden desmarcar elementos, cancelar o aplicar la selección; sin selección la aceptación queda deshabilitada. Después se pueden ajustar las horas con el arrastre habitual. Cada cambio de fecha, fuente, filtro o ajuste invalida la propuesta; al aceptarla se vuelve a calcular para comprobar también el paso del tiempo.

Se modifican las entidades reales por `CalendarViewModel.MoveItem`, compartido con el arrastre. Fecha y duración se guardan juntas por elemento. Las tareas de Polar pasan por `UpdateTask`, conservan su duración y quedan `Dirty` para la sincronización normal, también sin conexión. Las subtareas de Polar no tienen duración propia: sus huecos usan la estimación por defecto, sin añadir un almacén paralelo.

## Ajustes y valores iniciales

En **Ajustes → Calendario → Capacidad del día**:

| Opción | Valor inicial | Motivo |
| --- | --- | --- |
| Mostrar el planificador | Activado | Permite ocultar el balance y la propuesta si no forman parte del flujo del usuario. No borra fechas, estimaciones ni preferencias. |
| Avisar visualmente de sobrecarga y solapamientos | Activado | El aviso puede distraer a quien planifica de forma flexible. Desactivarlo mantiene los cálculos y la propuesta. |
| Duración por defecto | 30 minutos, entre 5 y 480 | La estimación depende del tipo de trabajo; solo se usa cuando no existe duración positiva. |

Se guardan por instalación en `AppSettings`, mediante `SettingsService`, y se aplican al instante. Desactivar el planificador conserva las otras dos preferencias. No hay un interruptor de programación automática porque no existe ninguna automatización: siempre es una acción explícita con vista previa.

## Persistencia y límites

No hay una transacción global entre los almacenes de Kanban, Polar y recordatorios. Cada elemento se guarda por su servicio; si falla el disco, la aplicación restaura en memoria el elemento cuyo guardado ha fallado, detiene el lote y notifica cuántos elementos se habían guardado. Hay que revisar el calendario antes de volver a proponerlo. No se promete deshacer un lote completo; las fechas se pueden cambiar con los controles habituales.

El balance es orientativo: no interpreta descansos, jornadas partidas, disponibilidad de otras personas ni disponibilidad en calendarios externos de día completo. Se reutilizan las proyecciones y los límites existentes de expansión de recurrencias. La consulta de capacidad incluye los bloques que empezaron antes de la fecha elegida y aún la ocupan, incluso si duran varios días, sin cambiar el contrato de consulta de las otras vistas.

## Verificación

- `DayCapacityPlannerTests`: carga, fusión de intervalos, solapamientos, duraciones, medianoche, prioridad, vencimiento, huecos, tareas que no caben, recurrencias, duplicados y tiempo pasado.
- `CalendarCapacityViewModelTests`: vista previa sin escrituras, selección, persistencia real, invalidación, desactivación, preferencias de aviso, dependencias y cola de Polar sin conexión.
- `SettingsViewModelTests`: persistencia de las opciones, conservación al desactivar y límites de duración.
- `CalendarCapacityUiTests`: vista real a 980 × 620 y 1400 × 900, selección, botón deshabilitado y ocultación del panel.
- Suites completas de servicios/viewmodels y de interfaz, además de las comprobaciones de recursos de idioma y `git diff --check`.
