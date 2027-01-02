using System.Globalization;
using System.IO.Compression;
using System.Text;
using enki.Models;
using enki.Services;
using SkiaSharp;

/// <summary>Tamaño de un vault sintético. <paramref name="FlatNotes"/> son las notas de la carpeta plana.</summary>
internal sealed record VaultProfile(string Name, int Notes, int FlatNotes, int Folders, int Attachments, int Cards)
{
    public static VaultProfile Parse(string name) => name.ToUpperInvariant() switch
    {
        "S" => new("S", 500, 100, 40, 100, 50),
        "M" => new("M", 5_000, 1_500, 250, 1_000, 500),
        "L" => new("L", 20_000, 10_000, 1_000, 5_000, 2_000),
        "XL" => new("XL", 50_000, 10_000, 2_500, 5_000, 2_000),
        _ => throw new ArgumentException($"Perfil desconocido: {name} (S, M, L o XL)")
    };
}

/// <summary>Genera un vault reproducible: la misma semilla da las mismas notas, carpetas, enlaces y tarjetas. Solo
/// cambian la clave y los identificadores de la sesión cifrada, que son aleatorios por diseño.</summary>
internal static class VaultGenerator
{
    private const int Seed = 20270101;
    public const string SessionPassword = "clave-sintetica";
    public const string FlatFolder = "Bandeja plana";

    /// <summary>Palabra que sale en una nota de cada mil, para medir una búsqueda con pocos aciertos.</summary>
    public const string RareWord = "zarzaparrilla";

    private static readonly string[] Words =
        ("año diseño español montaña niña sueño señal compañía mañana pequeño proyecto reunión análisis índice árbol " +
         "código memoria vista nota tarea calendario archivo sesión enlace búsqueda página sección título párrafo lista " +
         "tabla imagen gráfico informe cliente equipo plazo entrega revisión versión cambio mejora error prueba medida " +
         "tiempo semana trimestre objetivo resultado decisión riesgo coste presupuesto contrato factura correo llamada " +
         "viaje libro capítulo receta idea borrador resumen detalle ejemplo contexto motivo pregunta respuesta acción").Split(' ');

    private static readonly string[] Tags =
        ["trabajo", "personal", "diseño", "año-nuevo", "ideas", "lectura", "cliente", "urgente", "archivo", "español"];

    /// <summary>Crea <c>vault/</c> y <c>config/Enki/</c> dentro de <paramref name="directory"/>. Lanzar Enki con
    /// <c>XDG_CONFIG_HOME</c> en <c>config</c> abre ese vault sin tocar la configuración del usuario.</summary>
    /// <param name="maxNoteBytes">Recorta las notas gigantes, para medir el resto cuando ellas hacen fallar el recorrido.</param>
    public static void Generate(VaultProfile profile, string directory, int maxNoteBytes = int.MaxValue)
    {
        if (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any())
            throw new IOException($"'{directory}' no está vacío: el generador solo escribe en carpetas nuevas.");

        var random = new Random(Seed);
        var settings = new SettingsService(Path.Combine(directory, "config", "Enki"));
        var encryption = new SessionEncryptionService();
        var vault = new VaultService(settings, encryption);
        var root = Path.Combine(directory, "vault");
        vault.InitializeVault(root, seedWelcomeNote: false);

        var folders = CreateFolders(root, profile.Folders, random);
        var flat = Directory.CreateDirectory(Path.Combine(root, FlatFolder)).FullName;
        var titles = new string[profile.Notes];
        for (var i = 0; i < titles.Length; i++)
            // Uno de cada 200 títulos se repite: produce enlaces ambiguos.
            titles[i] = i % 200 == 199 ? titles[i - 1] : Title(random, i);

        var start = new DateTime(2024, 1, 1, 8, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < profile.Notes; i++)
        {
            var folder = i < profile.FlatNotes ? flat : folders[random.Next(folders.Count)];
            // Dos notas del mismo título van a carpetas distintas; si coinciden, se numera como hace la aplicación.
            var path = Path.Combine(folder, titles[i] + ".md");
            if (File.Exists(path)) path = Path.Combine(folder, $"{titles[i]} {i}.md");
            File.WriteAllText(path, Note(random, titles, i, Math.Min(SizeOf(random, i), maxNoteBytes)));
            File.SetLastWriteTimeUtc(path, start.AddMinutes(i * 20));
        }

        CreateAttachments(root, folders, profile.Attachments, random);
        CreateCards(vault, profile.Cards, random);
        CreateSession(vault, encryption, titles, random);

        settings.Settings.Language = "es-ES";
        settings.Settings.DebugLoggingEnabled = true;
        settings.Settings.StartupPage = "Dashboard";
        settings.Save();
    }

    private static List<string> CreateFolders(string root, int count, Random random)
    {
        var folders = new List<string> { root };
        // Una rama de diez niveles y el resto repartido a poca profundidad, como en un vault real.
        var deep = root;
        for (var level = 1; level <= 10; level++)
            folders.Add(deep = Directory.CreateDirectory(Path.Combine(deep, $"Nivel {level:00} ñ")).FullName);
        var shallow = new List<(string Path, int Depth)> { (root, 0) };
        while (folders.Count < count)
        {
            var (parent, depth) = shallow[random.Next(shallow.Count)];
            var path = Directory.CreateDirectory(Path.Combine(parent, $"{Word(random)} {folders.Count:0000}")).FullName;
            folders.Add(path);
            if (depth < 3) shallow.Add((path, depth + 1));
        }
        return folders;
    }

    /// <summary>La mayoría entre 1 y 20 KB, con media cercana a 10 KB; unas pocas de 128 KB, 1 MB y 5 MB.</summary>
    private static int SizeOf(Random random, int index) => index switch
    {
        20 => 5 * 1024 * 1024,
        40 or 60 => 1024 * 1024,
        _ when index % 500 == 80 => 128 * 1024,
        _ => (int)(1024 * Math.Exp(random.NextDouble() * Math.Log(28)))
    };

    private static string Note(Random random, string[] titles, int index, int size)
    {
        var text = new StringBuilder(size + 512);
        text.Append("---\ntags: [").Append(Tags[random.Next(Tags.Length)]).Append(", ").Append(Tags[random.Next(Tags.Length)])
            .Append("]\nestado: ").Append(index % 3 == 0 ? "abierto" : "cerrado").Append("\n---\n\n# ").Append(titles[index]).Append("\n\n");
        if (index % 1000 == 500) text.Append("Aquí aparece ").Append(RareWord).Append(".\n\n");
        while (Encoding.UTF8.GetByteCount(text.ToString(Math.Max(0, text.Length - 1), 1)) + text.Length < size)
        {
            switch (random.Next(12))
            {
                case 0: text.Append("## ").Append(Sentence(random, 4)).Append("\n\n"); break;
                case 1: text.Append("- [ ] ").Append(Sentence(random, 6)).Append("\n- [x] ").Append(Sentence(random, 5)).Append("\n\n"); break;
                case 2: text.Append("| Uno | Dos |\n| --- | ---: |\n| ").Append(Word(random)).Append(" | ").Append(random.Next(1000)).Append(" |\n\n"); break;
                case 3: text.Append("Ver [[").Append(titles[random.Next(titles.Length)]).Append("]] y ").Append(Sentence(random, 5)).Append(".\n\n"); break;
                case 4 when random.Next(4) == 0: text.Append("Enlace roto a [[No existe ").Append(random.Next(1000)).Append("]].\n\n"); break;
                case 5 when random.Next(4) == 0: text.Append("![imagen](../ausente-").Append(random.Next(100)).Append(".png)\n\n"); break;
                case 6 when random.Next(4) == 0: text.Append("```csharp\nvar total = ").Append(random.Next(1000)).Append(";\n```\n\n"); break;
                case 7 when random.Next(4) == 0: text.Append("Apunte rápido 🧠 🚀 ").Append(Sentence(random, 8)).Append(".\n\n"); break;
                default: text.Append(Sentence(random, 35)).Append(". **").Append(Sentence(random, 3)).Append("** ").Append(Sentence(random, 30)).Append(".\n\n"); break;
            }
        }
        return text.ToString();
    }

    /// <summary>Una nota suelta del tamaño pedido, con el mismo tipo de contenido que las del vault.</summary>
    public static string SampleNote(int size) => Note(new Random(Seed), ["Nota de muestra"], 0, size);

    private static string Title(Random random, int index) =>
        CultureInfo.GetCultureInfo("es-ES").TextInfo.ToTitleCase(Word(random)) + $" {Word(random)} {index:00000}";

    private static string Word(Random random) => Words[random.Next(Words.Length)];

    private static string Sentence(Random random, int words) => string.Join(' ', Enumerable.Range(0, words).Select(_ => Word(random)));

    /// <summary>60 % imágenes, 20 % PDF y 20 % ofimática. El contenido sale de unas decenas de archivos reales.</summary>
    private static void CreateAttachments(string root, List<string> folders, int count, Random random)
    {
        var images = Enumerable.Range(0, 24).Select(i => Image(random, i)).ToArray();
        var pdfs = Enumerable.Range(0, 8).Select(i => Pdf(random, i)).ToArray();
        var documents = Enumerable.Range(0, 8).Select(_ => Docx(Sentence(random, 400))).ToArray();
        // La mitad en una sola carpeta: es el caso que pone a prueba la rejilla de Archivos.
        var gallery = Directory.CreateDirectory(Path.Combine(root, "Galería")).FullName;
        for (var i = 0; i < count; i++)
        {
            var folder = i % 2 == 0 ? gallery : folders[random.Next(folders.Count)];
            var (bytes, extension) = (i % 10) switch
            {
                < 6 => (images[random.Next(images.Length)], i % 3 == 0 ? ".png" : ".jpg"),
                < 8 => (pdfs[random.Next(pdfs.Length)], ".pdf"),
                _ => (documents[random.Next(documents.Length)], ".docx")
            };
            File.WriteAllBytes(Path.Combine(folder, $"adjunto {i:00000}{extension}"), bytes);
        }
    }

    private static byte[] Image(Random random, int index)
    {
        using var bitmap = new SKBitmap(1600, 1200);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColor.FromHsl(index * 15, 60, 70));
        using var paint = new SKPaint { IsAntialias = true };
        for (var i = 0; i < 30; i++)
        {
            paint.Color = SKColor.FromHsl(random.Next(360), 70, random.Next(20, 80));
            canvas.DrawCircle(random.Next(1600), random.Next(1200), random.Next(20, 220), paint);
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 70);
        return data.ToArray();
    }

    private static byte[] Pdf(Random random, int index)
    {
        using var stream = new MemoryStream();
        using (var document = SKDocument.CreatePdf(stream))
        {
            using var paint = new SKPaint { Color = SKColors.Black };
            using var font = new SKFont(SKTypeface.Default, 11);
            for (var page = 0; page < 3 + index; page++)
            {
                var canvas = document.BeginPage(595, 842);
                for (var line = 0; line < 45; line++) canvas.DrawText(Sentence(random, 9), 50, 60 + line * 16, font, paint);
                document.EndPage();
            }
            document.Close();
        }
        return stream.ToArray();
    }

    private static byte[] Docx(string body)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string name, string content)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                writer.Write(content);
            }
            Add("[Content_Types].xml", "<?xml version=\"1.0\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
            Add("_rels/.rels", "<?xml version=\"1.0\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"r1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
            Add("word/document.xml", $"<?xml version=\"1.0\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>{body}</w:t></w:r></w:p></w:body></w:document>");
        }
        return stream.ToArray();
    }

    private static void CreateCards(VaultService vault, int count, Random random)
    {
        var kanban = new KanbanService(vault);
        var columns = kanban.DefaultBoard.Columns;
        var created = new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc);
        // Directamente en las columnas y con un solo guardado: crearlas una a una es justo lo que se quiere medir.
        for (var i = 0; i < count; i++)
            columns[i % columns.Count].Cards.Add(new KanbanCard
            {
                Id = $"tarjeta-{i:00000}", Title = Sentence(random, 5), Description = Sentence(random, 25),
                Priority = (KanbanPriority)(i % 3), CreatedUtc = created.AddMinutes(i),
                DueDateUtc = i % 4 == 0 ? created.AddDays(200 + i % 60) : null, Tags = [Tags[random.Next(Tags.Length)]],
                Subtasks = i % 5 == 0 ? [new KanbanSubtask { Id = $"sub-{i}", Title = Sentence(random, 4) }] : []
            });
        kanban.Save();
    }

    private static void CreateSession(VaultService vault, SessionEncryptionService encryption, string[] titles, Random random)
    {
        var sessions = new SessionService(vault);
        var (session, _) = sessions.CreateEncrypted("Sesión cifrada", SessionPassword);
        for (var i = 0; i < 50; i++)
            vault.CreateNote($"Privada {i:00}", session.RootPath, Note(random, titles, i + 1, 4096));
        sessions.Lock(session);
        _ = encryption;
    }
}
