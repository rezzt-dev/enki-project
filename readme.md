<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".docs/resources/project-icons/dark-icon/enki-icon-light.png">
  <source media="(prefers-color-scheme: light)" srcset=".docs/resources/project-icons/light-icon/enki-icon-dark.png">
  <img alt="Logotipo de Enki" src=".docs/resources/project-icons/dark-icon/enki-icon-light.png" width="96">
</picture>

# ENKI

**Tu segundo cerebro, en tu escritorio.**

Notas, tareas, calendario, archivos y hábitos en una sola aplicación.<br>
En tu ordenador, sin cuenta obligatoria y sin telemetría.

<p align="center"><a href="https://github.com/rezzt-dev/enki-project/releases/latest"><img alt="Última versión" src="https://img.shields.io/github/v/release/rezzt-dev/enki-project?label=versi%C3%B3n&amp;style=flat-square&amp;color=111111"></a> <img alt="Plataformas" src="https://img.shields.io/badge/plataformas-Windows%20%7C%20Linux%20%7C%20macOS-111111?style=flat-square"> <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8-111111?style=flat-square&amp;logo=dotnet&amp;logoColor=white"> <img alt="Avalonia" src="https://img.shields.io/badge/UI-Avalonia-111111?style=flat-square"> <a href="license.md"><img alt="Licencia" src="https://img.shields.io/badge/licencia-no%20comercial-111111?style=flat-square"></a></p>

<p align="center"><a href="#descargar-e-instalar"><b>Descargar</b></a> · <a href="#primeros-pasos"><b>Primeros&nbsp;pasos</b></a> · <a href="#qué-puedes-hacer"><b>Funciones</b></a> · <a href="#tus-datos-y-tu-privacidad"><b>Privacidad</b></a> · <a href="#información-técnica"><b>Información&nbsp;técnica</b></a></p>

[Read in English](readme.en.md)

<br>

<picture>
  <source media="(prefers-color-scheme: light)" srcset=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/light/04-notes.png">
  <img alt="Editor de notas de Enki con una tabla, una lista de tareas y el esquema de la nota" src=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/dark/04-notes.png" width="900">
</picture>

</div>

---

## Qué es Enki

Enki es una aplicación de escritorio para una sola persona: tú. Nace de una frustración sencilla: tener que abrir varias aplicaciones para saber qué importa hoy.

Cada cosa se guarda en su sitio, pero todo se relaciona cuando tiene sentido. Una nota puede estar vinculada a una tarea, esa tarea aparece en el calendario y una etiqueta agrupa contenido de varios apartados sin duplicarlo.

<table>
  <tr>
    <td width="33%" valign="top">
      <h3>📁 Tus datos son tuyos</h3>
      Las notas son archivos Markdown normales, en una carpeta que tú eliges. Puedes abrirlas con otro programa, copiarlas o respaldarlas como quieras.
    </td>
    <td width="33%" valign="top">
      <h3>🔌 Funciona sin internet</h3>
      Notas, archivos, Kanban, calendario, recordatorios, hábitos y estadísticas trabajan en tu equipo. La nube es opcional.
    </td>
    <td width="33%" valign="top">
      <h3>🛟 Cuida tu trabajo</h3>
      Autoguardado, historial de versiones, papelera y aviso cuando otro programa modifica una nota.
    </td>
  </tr>
  <tr>
    <td valign="top">
      <h3>🔗 Todo conectado</h3>
      Enlaces entre notas, grafo de relaciones, búsqueda global y un calendario que reúne todas tus fechas.
    </td>
    <td valign="top">
      <h3>🎨 A tu manera</h3>
      Tema claro, oscuro o propio, fuentes, zoom, atajos, panel de inicio y barra lateral configurables.
    </td>
    <td valign="top">
      <h3>🧘 Sin presión</h3>
      Los hábitos y las estadísticas describen lo que haces, sin puntos, premios ni mensajes de culpa.
    </td>
  </tr>
</table>

---

## Descargar e instalar

No necesitas saber programar. Descarga el archivo de tu sistema desde la página de la [**última versión**](https://github.com/rezzt-dev/enki-project/releases/latest):

| Sistema | Archivo (versión `0.2.0`) | Qué hacer |
| --- | --- | --- |
| 🪟 **Windows** (64 bits) | `enki-0.2.0-win-x64-portable-DEV.zip` | Descomprime y abre Enki. Es una versión portátil de desarrollo, sin instalador. |
| 🍎 **macOS** (Apple Silicon) | `Enki-0.2.0-macos-arm64.zip` | Descomprime y arrastra **Enki** a Aplicaciones. |
| 🍎 **macOS** (Intel) | `Enki-0.2.0-macos-x86_64.zip` | Descomprime y arrastra **Enki** a Aplicaciones. |
| 🐧 **Linux** (64 bits) | `enki-0.2.0-linux-amd64.tar.gz` | Descomprime y ejecuta `install.sh` (ver abajo). |

<details>
<summary><b>🐧 Instalación en Linux, paso a paso</b></summary>

<br>

```bash
mkdir enki-instalador
tar -xzf enki-0.2.0-linux-amd64.tar.gz -C enki-instalador
cd enki-instalador
./install.sh      # pide tu contraseña de administrador
```

Después, busca **Enki** en el menú de aplicaciones. Para desinstalarlo, ejecuta `./uninstall.sh`.

</details>

<details>
<summary><b>⚠️ Mi sistema muestra un aviso de seguridad</b></summary>

<br>

Los paquetes todavía no llevan la firma de un certificado comercial, así que el sistema puede desconfiar la primera vez.

- **Windows:** si aparece *«Windows protegió tu PC»*, pulsa **Más información → Ejecutar de todas formas**.
- **macOS:** si indica que el desarrollador no está identificado, haz clic derecho sobre Enki y elige **Abrir**, o permítelo en **Ajustes del Sistema → Privacidad y seguridad**.

Hazlo solo con archivos descargados desde este repositorio.

</details>

> [!NOTE]
> Este documento describe el código actual, que va por delante de la versión `0.2.0`. Algunas funciones (el asistente de IA, entre otras) llegarán en la próxima publicación. El detalle está en el [registro de cambios](changelog.md).

---

## Primeros pasos

1. **Elige el idioma** al abrir Enki por primera vez.
2. **Elige tu almacén** (*vault*): la carpeta donde vivirán tus notas. Puede ser nueva o una que ya tengas.
3. **Escribe tu primera nota.** Prueba a teclear `/` para insertar títulos, tablas o listas sin aprender la sintaxis.
4. **Explora a tu ritmo.** Oculta de la barra lateral lo que no uses y coloca en el inicio lo que quieras ver.

### Atajos que conviene conocer

| Atajo | Para qué sirve |
| --- | --- |
| <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>K</kbd> | Abrir la paleta de comandos y hacer casi cualquier cosa |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Espacio</kbd> | Captura rápida desde cualquier lugar (según el sistema) |
| <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>Enter</kbd> | Modo enfoque: solo tú y la nota |
| <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>9</kbd> | Abrir el asistente, si lo has activado |

Todos se pueden cambiar en los ajustes.

---

## Un vistazo

<table>
  <tr>
    <td width="50%">
      <img alt="Tablero Kanban con las columnas Por hacer, En progreso y Hecho" src=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/dark/03-kanban.png">
      <p align="center"><b>Kanban</b> · tus tareas, de un vistazo</p>
    </td>
    <td width="50%">
      <img alt="Calendario mensual con tareas y recordatorios" src=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/dark/02-calendar.png">
      <p align="center"><b>Calendario</b> · todas las fechas juntas</p>
    </td>
  </tr>
  <tr>
    <td>
      <img alt="Explorador de archivos con carpetas, imágenes y documentos PDF" src=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/dark/05-files.png">
      <p align="center"><b>Archivos</b> · con vista previa integrada</p>
    </td>
    <td>
      <img alt="Grafo de notas agrupadas por sesiones" src=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/dark/06-sessions.png">
      <p align="center"><b>Sesiones</b> · el mapa de tus ideas</p>
    </td>
  </tr>
</table>

<details>
<summary><b>Ver más pantallas</b>: inicio, hábitos, recordatorios, estadísticas y ajustes</summary>

<br>

<table>
  <tr>
    <td width="50%">
      <img alt="Panel de inicio con accesos rápidos, tareas de hoy y actividad" src=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/dark/01-dashboard.png">
      <p align="center"><b>Inicio</b></p>
    </td>
    <td width="50%">
      <img alt="Seguimiento de hábitos con cuadrícula de constancia" src=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/dark/07-habits.png">
      <p align="center"><b>Hábitos</b></p>
    </td>
  </tr>
  <tr>
    <td>
      <img alt="Lista de recordatorios próximos" src=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/dark/08-reminders.png">
      <p align="center"><b>Recordatorios</b></p>
    </td>
    <td>
      <img alt="Estadísticas de notas, tareas y hábitos" src=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/dark/10-statistics.png">
      <p align="center"><b>Estadísticas</b></p>
    </td>
  </tr>
  <tr>
    <td>
      <img alt="Centro de notificaciones" src=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/dark/09-notifications.png">
      <p align="center"><b>Notificaciones</b></p>
    </td>
    <td>
      <img alt="Ajustes generales de Enki" src=".docs/resources/program-screenshots/espa%C3%B1ol-espa%C3%B1a/dark/11-settings.png">
      <p align="center"><b>Ajustes</b></p>
    </td>
  </tr>
</table>

</details>

---

## Qué puedes hacer

Despliega el apartado que te interese.

<details>
<summary><b>✍️ Escribir y organizar notas</b></summary>

<br>

- Notas Markdown en carpetas, con pestañas que se recuperan al volver a abrir Enki.
- Formato visible mientras escribes, barra de formato, atajos y comandos con `/`.
- Tablas, imágenes, bloques de código, avisos, fórmulas y diagramas Mermaid.
- Enlaces `[[entre notas]]`, inserción de una nota dentro de otra con `![[nota]]`, esquema y referencias entrantes.
- Plantillas reutilizables y notas diarias con su calendario.
- Vista completa o simplificada, modo enfoque, buscar y reemplazar.
- Exportación a HTML, PDF o imagen.

</details>

<details>
<summary><b>⚡ Capturar ideas sin perder el hilo</b></summary>

<br>

- Ventana de captura rápida desde la bandeja del sistema o con un atajo.
- Guarda como nota o como tarjeta Kanban; el borrador se conserva si la cierras.
- Pega la dirección de una página web para guardarla como nota legible.

</details>

<details>
<summary><b>✅ Planificar tareas y tiempo</b></summary>

<br>

- Tableros Kanban con prioridad, fecha límite, etiquetas, subtareas y nota vinculada.
- Archivo de tareas completadas sin perderlas del calendario ni de las estadísticas.
- Calendario por mes, semana, día y agenda, con arrastrar y soltar para cambiar fechas.
- Recordatorios con repetición, aplazamiento y horario de no molestar.
- Hábitos diarios o por días de la semana.

</details>

<details>
<summary><b>🧭 Encontrar y relacionar</b></summary>

<br>

- Búsqueda global en notas, tarjetas, tareas y recordatorios.
- Sesiones para separar proyectos, con grafo interactivo de relaciones.
- Gestor de etiquetas: renombra, fusiona o elimina en todos los apartados a la vez.
- Panel de inicio con bloques que eliges y colocas tú.
- Estadísticas de actividad por semana, mes o historial completo.

</details>

<details>
<summary><b>🗂️ Guardar otros archivos</b></summary>

<br>

- Imágenes, PDF, audio, vídeo, código y otros adjuntos.
- Vista previa sin salir de Enki, filtros y ordenación.

</details>

<details>
<summary><b>🤖 Asistente de IA (opcional y apagado por defecto)</b></summary>

<br>

- Conversa sobre tus notas en una sección propia o en un panel lateral.
- Elige proveedor: **Claude**, **OpenAI**, **Gemini** o modelos locales con **Ollama**.
- Puede consultar y modificar contenido de tu almacén; antes de leer por su cuenta pide permiso en cada chat.
- Puedes revisar los cambios en notas antes de aplicarlos y revertir una respuesta.
- Agentes reutilizables para tareas concretas y biblioteca de habilidades (*skills*).

Cada proveedor en la nube requiere tu propia cuenta o clave y tiene sus condiciones y costes. Consulta la [guía del asistente](.docs/project-info/asistente-ia.md).

</details>

<details>
<summary><b>🌍 Idiomas y accesibilidad</b></summary>

<br>

- Español (España y Latinoamérica), inglés (EE. UU. y Reino Unido), alemán y francés, con cambio inmediato.
- Navegación con teclado, nombres accesibles y orden de foco para tecnologías de asistencia.
- Zoom general entre el `50 %` y el `200 %`.

</details>

---

## Tus datos y tu privacidad

```mermaid
flowchart LR
    Tu([Tú]) --> Enki[Enki]
    Enki --> Vault[(Tu carpeta<br>de notas)]
    Enki -. opcional .-> Polar[Polar<br>sincronizar tareas]
    Enki -. opcional .-> IA[Proveedor de IA<br>que tú elijas]
```

| Pregunta | Respuesta |
| --- | --- |
| ¿Dónde están mis notas? | En la carpeta que elegiste, como archivos `.md`. |
| ¿Necesito una cuenta? | No. Solo si quieres usar Polar o un proveedor de IA. |
| ¿Hay telemetría? | No. Enki tampoco envía tus notas a un servidor propio. |
| ¿Cuándo se conecta a internet? | En funciones que tú usas o activas: Polar, el asistente, guardar una web, cargar imágenes remotas o buscar versiones nuevas. |
| ¿Puedo proteger un proyecto? | Sí. Las sesiones con contraseña cifran notas y adjuntos. |
| ¿Puedo sincronizar mis notas? | Sí, con Syncthing, iCloud Drive o Google Drive: [guía de sincronización](.docs/project-info/sincronizacion-privada-notas.md). |

> [!IMPORTANT]
> En las sesiones protegidas, los **nombres de archivo, las carpetas y las fechas** siguen visibles en el disco. Guarda tu contraseña y tus códigos de recuperación en un lugar seguro.

> [!TIP]
> Haz copias de seguridad de tu almacén. Enki puede crear una copia `.zip` y exportar tus ajustes.

---

## Preguntas frecuentes

<details>
<summary><b>¿Puedo usar mis notas de Obsidian u otro editor?</b></summary>

<br>

Sí. Elige su carpeta como almacén. Enki usa Markdown y admite `[[enlaces]]`, inserciones `![[...]]` y avisos al estilo de Obsidian. No es compatible con sus complementos.

</details>

<details>
<summary><b>¿Qué pasa si borro algo sin querer?</b></summary>

<br>

Va a la papelera, desde donde puedes restaurarlo. Las notas tienen además historial de versiones.

</details>

<details>
<summary><b>¿Es gratis?</b></summary>

<br>

Sí para uso personal, educativo, de investigación o de evaluación. El uso comercial requiere autorización: consulta la [licencia](license.md).

</details>

<details>
<summary><b>¿Dónde informo de un error o propongo una mejora?</b></summary>

<br>

En las [incidencias del repositorio](https://github.com/rezzt-dev/enki-project/issues). No adjuntes notas privadas ni claves.

</details>

---

## Información técnica

### Tecnologías

| Área | Elección |
| --- | --- |
| Lenguaje y plataforma | C# sobre .NET 8 |
| Interfaz | Avalonia 12 |
| Arquitectura | MVVM con CommunityToolkit.Mvvm y composición manual de servicios |
| Almacenamiento | Markdown en el almacén y JSON para datos auxiliares |
| Sincronización de tareas | Supabase (opcional) |
| Pruebas | xUnit, de lógica y de interfaz |

### Compilar desde el código

Necesitas el SDK de .NET indicado en [`global.json`](enki/global.json) (rama `10.0`).

```bash
git clone https://github.com/rezzt-dev/enki-project.git
cd enki-project/enki

dotnet run --project src/enki/enki.csproj           # ejecutar
dotnet test tests/enki.Tests/enki.Tests.csproj      # pruebas de lógica
dotnet test tests/enki.UITests/enki.UITests.csproj  # pruebas de interfaz
```

Los builds de desarrollo usan datos separados de los de una instalación normal.

En Linux también puedes compilar e instalar para tu usuario, sin permisos de administrador, con `scripts/install-linux.sh` desde la raíz del repositorio.

### Estructura

```text
enki-project/
├── enki/
│   ├── src/enki/       aplicación (models, services, viewmodels, views)
│   ├── tests/          pruebas de lógica y de interfaz
│   └── packaging/      paquetes para Windows, Linux y macOS
├── scripts/            instaladores desde el código
├── .docs/              documentación y recursos
└── changelog.md
```

<details>
<summary><b>Activar Polar en un entorno de desarrollo</b></summary>

<br>

Crea `enki/local.properties` (ignorado por Git):

```properties
SUPABASE_URL=<url-del-proyecto>
SUPABASE_ANON_KEY=<clave-publicable>
```

No uses nunca una clave secreta de servidor. Sin este archivo, las funciones locales siguen disponibles en desarrollo; `dotnet publish` sí exige la configuración. Más detalles en [empaquetado y distribución](.docs/project-info/empaquetado-y-distribucion.md).

</details>

### Documentación

| Tema | Documento |
| --- | --- |
| Funciones existentes | [Inventario funcional](.docs/project-info/inventario-funcionalidades-y-mejora-continua.md) |
| Plan de mejoras | [Roadmap](.docs/project-info/analisis-proyecto/roadmap.md) |
| Editor | [Editor Markdown](.docs/project-info/editor-markdown.md) |
| Sincronización de tareas | [Polar y Supabase](.docs/project-info/supabase-sync/00-README.md) |
| Diseño | [Sistema de diseño](.docs/project-info/sistema-diseno-web.md) |
| Publicación | [Empaquetado y distribución](.docs/project-info/empaquetado-y-distribucion.md) |
| Contribuir | [Guía del repositorio](agents.md) y [gestión de Git](.docs/manager.md) |

---

<div align="center">

**Enki** · creado por [rezzt-dev](https://github.com/rezzt-dev)

[Registro de cambios](changelog.md) · [Licencia](license.md) · [Volver arriba](#enki)

</div>
