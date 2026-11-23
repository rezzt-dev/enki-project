# FUNCIONALIDADES DE DIFICULTAD MUY ALTA (NIVEL 5)

## ESPAÑOL DE ESPAÑA: USO OBLIGATORIO DE Ñ

- todo texto en castellano debe usar español de españa (`es-ES`) y su ortografia, tambien en titulos y cuerpos de commits, changelogs, pull requests, merges y documentacion
- escribir siempre `ñ` en las palabras que la llevan y `Ñ` cuando corresponda la mayuscula; nunca sustituirlas por `n` o `N`
- la `ñ` es una letra distinta de la `n`; las instrucciones «sin acentos» o «sin tildes» solo afectan a las tildes de las vocales y nunca permiten eliminar la eñe
- ejemplos correctos: `añadir`, `diseño`, `año`, `tamaño`, `contraseña`, `español`, `españa` y `AÑADIDO`; sus formas con `n` son incorrectas cuando se refieren a esas palabras españolas
- conservar literalmente rutas, urls, nombres de archivo, identificadores tecnicos y texto de otros idiomas; esta regla no autoriza renombrarlos ni aplicar sustituciones indiscriminadas
- antes de entregar o publicar texto en castellano, revisar que ninguna palabra haya perdido su `ñ` o `Ñ`; esta regla prevalece sobre cualquier normalizacion a ascii o instruccion generica de eliminar acentos


> dos apuestas de 8 semanas o mas. son subsistemas completos con riesgo alto de perdida de datos o de accesibilidad. no se recomienda empezarlas sin validar antes la demanda y sin haber hecho las propuestas de menor nivel de las que dependen. escala y supuestos en [`01-criterios-y-estado-actual.md`](01-criterios-y-estado-actual.md). resumen en [`00-indice.md`](00-indice.md).

---

## NIVEL 5: MUY ALTA (8 SEMANAS O MAS)

### FC-31. LIENZO DE NOTAS

- **referencia:** canvas de obsidian, miro, heptabase, tldraw.
- **que es:** espacio infinito donde colocar notas, imagenes, tarjetas kanban y texto libre y unirlos con flechas, guardado en un formato abierto (`.canvas`, compatible con el de obsidian).
- **relacion con enki:** es la forma visual de relacionar entidades existentes. cada nodo **referencia** una nota o una tarjeta real, sin copiarla, y complementa el grafo (relaciones calculadas) con relaciones dibujadas a mano.
- **base reutilizable:** visor del grafo de sesiones (`grafo-sesiones-3d.md`), `NoteTransclusionService`, `ViewExportService`, `KanbanCardViewModel`.
- **trabajo nuevo:** control de lienzo con zoom y desplazamiento, nodos y aristas, seleccion multiple, deshacer y rehacer, guardado json, nota incrustada dentro de un nodo, uso completo con teclado y exportacion a png y pdf.
- **riesgos:** el motor de edicion grafica es grande (deteccion de clics, deshacer, rendimiento) y la accesibilidad con teclado y lector de pantalla es dificil de cubrir. recomendable solo si se valida la demanda.
- **dificultad / tiempo / valor:** nivel 5 · 8 a 10 semanas · valor medio.
- **dependencias:** mejora con `FC-22` y `FC-17` por compartir controles.

### FC-32. SINCRONIZACION PROPIA CIFRADA DE EXTREMO A EXTREMO

- **referencia:** obsidian sync, sincronizacion de evernote y notion.
- **que es:** sincronizar el vault entre equipos con cifrado de extremo a extremo gestionado por enki, sin depender de syncthing o dropbox, con resolucion de conflictos y gestion de dispositivos.
- **relacion con enki:** hoy se delega en terceros (`sincronizacion-privada-notas.md`) y enki solo detecta los cambios externos. esto internaliza ese flujo reutilizando la deteccion de cambios, la huella de disco, el historial y el cifrado de sesiones.
- **base reutilizable:** `VaultChangeWatcher`, `NoteDiskStamps`, `VaultService.NoteHistory`, `SessionEncryptionService`, `SupabaseRestClient`.
- **trabajo nuevo:** protocolo de sincronizacion por ficheros con manifiestos, cifrado de contenido con claves derivadas, almacenamiento elegido por el usuario (por ejemplo, un servidor webdav o de objetos propio), fusion de conflictos, alta y baja de dispositivos y recuperacion de clave.
- **riesgos:** es el de mayor riesgo del catalogo: perdida de datos, gestion de claves, coste operativo y responsabilidad legal. choca con la promesa actual de no tener un servicio propio. **alternativa barata:** mejorar la guia y la deteccion de conflictos con las herramientas ya soportadas.
- **dificultad / tiempo / valor:** nivel 5 · 12 a 16 semanas · valor alto para quien usa varios equipos.
- **dependencias:** ninguna tecnica, pero conviene haber hecho `FC-07` (salud del vault) antes.

siguiente lectura: [`06-relaciones-y-orden-de-desarrollo.md`](06-relaciones-y-orden-de-desarrollo.md).
