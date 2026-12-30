<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".docs/resources/project-icons/dark-icon/enki-icon-light.png">
  <source media="(prefers-color-scheme: light)" srcset=".docs/resources/project-icons/light-icon/enki-icon-dark.png">
  <img alt="Enki logo" src=".docs/resources/project-icons/dark-icon/enki-icon-light.png" width="96">
</picture>

# ENKI

**Your second brain, on your desktop.**

Notes, tasks, calendar, files and habits in a single application.<br>
On your computer, with no mandatory account and no telemetry.

<p align="center"><a href="https://github.com/rezzt-dev/enki-project/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/rezzt-dev/enki-project?label=release&amp;style=flat-square&amp;color=111111"></a> <img alt="Platforms" src="https://img.shields.io/badge/platforms-Windows%20%7C%20Linux%20%7C%20macOS-111111?style=flat-square"> <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8-111111?style=flat-square&amp;logo=dotnet&amp;logoColor=white"> <img alt="Avalonia" src="https://img.shields.io/badge/UI-Avalonia-111111?style=flat-square"> <a href="license.md"><img alt="License" src="https://img.shields.io/badge/license-non--commercial-111111?style=flat-square"></a></p>

<p align="center"><a href="#download-and-install"><b>Download</b></a> · <a href="#getting-started"><b>Getting&nbsp;started</b></a> · <a href="#what-you-can-do"><b>Features</b></a> · <a href="#your-data-and-privacy"><b>Privacy</b></a> · <a href="#technical-details"><b>Technical&nbsp;details</b></a></p>

[Leer en castellano](readme.md)

<br>

<picture>
  <source media="(prefers-color-scheme: light)" srcset=".docs/resources/program-screenshots/ingles-uk/light/04-notes.png">
  <img alt="Enki note editor with a table, a task list and the note outline" src=".docs/resources/program-screenshots/ingles-uk/dark/04-notes.png" width="900">
</picture>

</div>

---

## What Enki is

Enki is a desktop application for one person: you. It grew out of a simple frustration: having to open several applications just to know what matters today.

Each thing is kept in its proper place, yet everything connects when that makes sense. A note can be linked to a task, that task appears in the calendar and one tag groups content from several areas without duplicating it.

<table>
  <tr>
    <td width="33%" valign="top">
      <h3>📁 Your data is yours</h3>
      Notes are ordinary Markdown files in a folder you choose. Open them with another program, copy them or back them up however you like.
    </td>
    <td width="33%" valign="top">
      <h3>🔌 Works offline</h3>
      Notes, files, Kanban, calendar, reminders, habits and statistics run on your computer. The cloud is optional.
    </td>
    <td width="33%" valign="top">
      <h3>🛟 Looks after your work</h3>
      Autosave, version history, trash and a warning when another program changes a note.
    </td>
  </tr>
  <tr>
    <td valign="top">
      <h3>🔗 All connected</h3>
      Links between notes, a relationship graph, global search and one calendar for all your dates.
    </td>
    <td valign="top">
      <h3>🎨 Your way</h3>
      Light, dark or custom theme, plus configurable fonts, zoom, shortcuts, home screen and sidebar.
    </td>
    <td valign="top">
      <h3>🧘 No pressure</h3>
      Habits and statistics describe what you do, without points, prizes or guilt trips.
    </td>
  </tr>
</table>

---

## Download and install

You do not need to know how to code. Download the file for your system from the [**latest release**](https://github.com/rezzt-dev/enki-project/releases/latest) page:

| System | File (version `0.2.0`) | What to do |
| --- | --- | --- |
| 🪟 **Windows** (64-bit) | `enki-0.2.0-win-x64-portable-DEV.zip` | Unzip it and open Enki. It is a portable development build, with no installer. |
| 🍎 **macOS** (Apple Silicon) | `Enki-0.2.0-macos-arm64.zip` | Unzip it and drag **Enki** into Applications. |
| 🍎 **macOS** (Intel) | `Enki-0.2.0-macos-x86_64.zip` | Unzip it and drag **Enki** into Applications. |
| 🐧 **Linux** (64-bit) | `enki-0.2.0-linux-amd64.tar.gz` | Extract it and run `install.sh` (see below). |

<details>
<summary><b>🐧 Installing on Linux, step by step</b></summary>

<br>

```bash
mkdir enki-installer
tar -xzf enki-0.2.0-linux-amd64.tar.gz -C enki-installer
cd enki-installer
./install.sh      # asks for your administrator password
```

Then look for **Enki** in your application menu. To uninstall it, run `./uninstall.sh`.

</details>

<details>
<summary><b>⚠️ My system shows a security warning</b></summary>

<br>

The packages are not yet signed with a commercial certificate, so your system may distrust them the first time.

- **Windows:** if you see *"Windows protected your PC"*, choose **More info → Run anyway**.
- **macOS:** if it says the developer cannot be identified, right-click Enki and choose **Open**, or allow it under **System Settings → Privacy & Security**.

Only do this with files downloaded from this repository.

</details>

> [!NOTE]
> This document describes the current code, which is ahead of version `0.2.0`. Some features (the AI assistant, among others) will arrive in the next release. See the [changelog](changelog.md) for details.

---

## Getting started

1. **Choose your language** when you open Enki for the first time.
2. **Choose your vault:** the folder where your notes will live. It can be new or one you already have.
3. **Write your first note.** Type `/` to insert headings, tables or lists without learning the syntax.
4. **Explore at your own pace.** Hide what you do not use from the sidebar and put what you want to see on the home screen.

### Shortcuts worth knowing

| Shortcut | What it does |
| --- | --- |
| <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>K</kbd> | Open the command palette and do almost anything |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Space</kbd> | Quick capture from anywhere (system permitting) |
| <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>Enter</kbd> | Focus mode: just you and the note |
| <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>9</kbd> | Open the assistant, if you have enabled it |

All of them can be changed in the settings.

---

## A quick look

<table>
  <tr>
    <td width="50%">
      <img alt="Kanban board with its columns and cards" src=".docs/resources/program-screenshots/ingles-uk/dark/03-kanban.png">
      <p align="center"><b>Kanban</b> · your tasks at a glance</p>
    </td>
    <td width="50%">
      <img alt="Monthly calendar with tasks and reminders" src=".docs/resources/program-screenshots/ingles-uk/dark/02-calendar.png">
      <p align="center"><b>Calendar</b> · all your dates together</p>
    </td>
  </tr>
  <tr>
    <td>
      <img alt="File explorer with folders, images and PDF documents" src=".docs/resources/program-screenshots/ingles-uk/dark/05-files.png">
      <p align="center"><b>Files</b> · with built-in preview</p>
    </td>
    <td>
      <img alt="Graph of notes grouped into sessions" src=".docs/resources/program-screenshots/ingles-uk/dark/06-sessions.png">
      <p align="center"><b>Sessions</b> · a map of your ideas</p>
    </td>
  </tr>
</table>

<details>
<summary><b>See more screens</b>: home, habits, reminders, statistics and settings</summary>

<br>

<table>
  <tr>
    <td width="50%">
      <img alt="Dashboard with quick access, today's tasks and activity" src=".docs/resources/program-screenshots/ingles-uk/dark/01-dashboard.png">
      <p align="center"><b>Dashboard</b></p>
    </td>
    <td width="50%">
      <img alt="Habit tracking with a consistency grid" src=".docs/resources/program-screenshots/ingles-uk/dark/07-habits.png">
      <p align="center"><b>Habits</b></p>
    </td>
  </tr>
  <tr>
    <td>
      <img alt="List of upcoming reminders" src=".docs/resources/program-screenshots/ingles-uk/dark/08-reminders.png">
      <p align="center"><b>Reminders</b></p>
    </td>
    <td>
      <img alt="Statistics for notes, tasks and habits" src=".docs/resources/program-screenshots/ingles-uk/dark/10-statistics.png">
      <p align="center"><b>Statistics</b></p>
    </td>
  </tr>
  <tr>
    <td>
      <img alt="Notification centre" src=".docs/resources/program-screenshots/ingles-uk/dark/09-notifications.png">
      <p align="center"><b>Notifications</b></p>
    </td>
    <td>
      <img alt="Enki general settings" src=".docs/resources/program-screenshots/ingles-uk/dark/11-settings.png">
      <p align="center"><b>Settings</b></p>
    </td>
  </tr>
</table>

</details>

---

## What you can do

Expand the section you are interested in.

<details>
<summary><b>✍️ Write and organise notes</b></summary>

<br>

- Markdown notes in folders, with tabs that are restored when you reopen Enki.
- Formatting visible as you write, a formatting toolbar, shortcuts and `/` commands.
- Tables, images, code blocks, callouts, formulae and Mermaid diagrams.
- `[[Links between notes]]`, one note embedded in another with `![[note]]`, outline and backlinks.
- Reusable templates and daily notes with their own calendar.
- Full or simplified view, focus mode, find and replace.
- Export to HTML, PDF or image.

</details>

<details>
<summary><b>⚡ Capture ideas without losing your thread</b></summary>

<br>

- Quick capture window from the system tray or with a shortcut.
- Save as a note or as a Kanban card; the draft is kept if you close it.
- Paste a web page address to save it as a readable note.

</details>

<details>
<summary><b>✅ Plan tasks and time</b></summary>

<br>

- Kanban boards with priority, due date, tags, subtasks and a linked note.
- Archive completed tasks without losing them from the calendar or statistics.
- Month, week, day and agenda calendar views, with drag and drop to change dates.
- Reminders with recurrence, snoozing and do not disturb hours.
- Daily habits or habits for specific weekdays.

</details>

<details>
<summary><b>🧭 Find and connect</b></summary>

<br>

- Global search across notes, cards, tasks and reminders.
- Sessions to keep projects apart, with an interactive relationship graph.
- Tag manager: rename, merge or remove across every area at once.
- Dashboard with blocks that you choose and arrange.
- Activity statistics for a week, a month or all time.

</details>

<details>
<summary><b>🗂️ Keep other files</b></summary>

<br>

- Images, PDF, audio, video, code and other attachments.
- Preview without leaving Enki, with filters and sorting.

</details>

<details>
<summary><b>🤖 AI assistant (optional and off by default)</b></summary>

<br>

- Chat about your notes in a dedicated section or a side panel.
- Choose a provider: **Claude**, **OpenAI**, **Gemini** or local models with **Ollama**.
- It can read and change content in your vault; before reading on its own it asks permission in each chat.
- You can review note changes before applying them and revert a reply.
- Reusable agents for specific tasks and a skills library.

Each cloud provider requires your own account or key and has its own terms and costs. See the [assistant guide (in Spanish)](.docs/project-info/asistente-ia.md).

</details>

<details>
<summary><b>🌍 Languages and accessibility</b></summary>

<br>

- Spanish (Spain and Latin America), English (US and UK), German and French, switched instantly.
- Keyboard navigation, accessible names and focus order for assistive technologies.
- Overall zoom between `50 %` and `200 %`.

</details>

---

## Your data and privacy

```mermaid
flowchart LR
    You([You]) --> Enki[Enki]
    Enki --> Vault[(Your notes<br>folder)]
    Enki -. optional .-> Polar[Polar<br>task sync]
    Enki -. optional .-> AI[AI provider<br>of your choice]
```

| Question | Answer |
| --- | --- |
| Where are my notes? | In the folder you chose, as `.md` files. |
| Do I need an account? | No. Only if you want to use Polar or an AI provider. |
| Is there telemetry? | No. Enki does not send your notes to its own server either. |
| When does it go online? | For features you use or enable: Polar, the assistant, saving a web page, loading remote images or checking for new versions. |
| Can I protect a project? | Yes. Password-protected sessions encrypt notes and attachments. |
| Can I sync my notes? | Yes, with Syncthing, iCloud Drive or Google Drive: [syncing guide (in Spanish)](.docs/project-info/sincronizacion-privada-notas.md). |

> [!IMPORTANT]
> In protected sessions, **file names, folders and dates** remain visible on disk. Keep your password and recovery codes somewhere safe.

> [!TIP]
> Back up your vault. Enki can create a `.zip` copy and export your settings.

---

## Frequently asked questions

<details>
<summary><b>Can I use my notes from Obsidian or another editor?</b></summary>

<br>

Yes. Choose their folder as your vault. Enki uses Markdown and supports `[[links]]`, `![[...]]` embeds and Obsidian-style callouts. It is not compatible with Obsidian plugins.

</details>

<details>
<summary><b>What if I delete something by accident?</b></summary>

<br>

It goes to the trash, where you can restore it. Notes also keep a version history.

</details>

<details>
<summary><b>Is it free?</b></summary>

<br>

Yes for personal, educational, research or evaluation use. Commercial use requires permission: see the [license](license.md).

</details>

<details>
<summary><b>Where do I report a bug or suggest an improvement?</b></summary>

<br>

In the [repository issues](https://github.com/rezzt-dev/enki-project/issues). Do not attach private notes or keys.

</details>

---

## Technical details

### Technology

| Area | Choice |
| --- | --- |
| Language and platform | C# on .NET 8 |
| Interface | Avalonia 12 |
| Architecture | MVVM with CommunityToolkit.Mvvm and manual service composition |
| Storage | Markdown in the vault and JSON for supporting data |
| Task sync | Supabase (optional) |
| Testing | xUnit, for logic and interface |

### Build from source

You need the .NET SDK set in [`global.json`](enki/global.json) (`10.0` band).

```bash
git clone https://github.com/rezzt-dev/enki-project.git
cd enki-project/enki

dotnet run --project src/enki/enki.csproj           # run
dotnet test tests/enki.Tests/enki.Tests.csproj      # logic tests
dotnet test tests/enki.UITests/enki.UITests.csproj  # interface tests
```

Development builds use data kept apart from that of a normal installation.

On Linux you can also build and install for your user, without administrator rights, with `scripts/install-linux.sh` from the repository root.

### Layout

```text
enki-project/
├── enki/
│   ├── src/enki/       application (models, services, viewmodels, views)
│   ├── tests/          logic and interface tests
│   └── packaging/      packages for Windows, Linux and macOS
├── scripts/            installers from source
├── .docs/              documentation and assets
└── changelog.md
```

<details>
<summary><b>Enable Polar in a development environment</b></summary>

<br>

Create `enki/local.properties` (ignored by Git):

```properties
SUPABASE_URL=<project-url>
SUPABASE_ANON_KEY=<publishable-key>
```

Never use a secret server key. Without this file, local features remain available in development; `dotnet publish` does require the configuration. More in [packaging and distribution (in Spanish)](.docs/project-info/empaquetado-y-distribucion.md).

</details>

### Documentation

The project documentation is written in Spanish.

| Topic | Document |
| --- | --- |
| Existing features | [Feature inventory](.docs/project-info/inventario-funcionalidades-y-mejora-continua.md) |
| Improvement plan | [Roadmap](.docs/project-info/analisis-proyecto/roadmap.md) |
| Editor | [Markdown editor](.docs/project-info/editor-markdown.md) |
| Task sync | [Polar and Supabase](.docs/project-info/supabase-sync/00-README.md) |
| Design | [Design system](.docs/project-info/sistema-diseno-web.md) |
| Releases | [Packaging and distribution](.docs/project-info/empaquetado-y-distribucion.md) |
| Contributing | [Repository guide](agents.md) and [Git management](.docs/manager.md) |

---

<div align="center">

**Enki** · created by [rezzt-dev](https://github.com/rezzt-dev)

[Changelog](changelog.md) · [License](license.md) · [Back to top](#enki)

</div>
