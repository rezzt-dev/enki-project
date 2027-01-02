// Banco de rendimiento de Enki. Datos sintéticos en carpetas nuevas: nunca abre el vault configurado del usuario.
//   generate <S|M|L|XL> <carpeta> [bytes]  crea vault/ y config/Enki/; bytes recorta las notas más grandes
//   services <carpeta> [grupo]  mide los servicios sobre ese vault; grupos: read, search, editor, rename, kanban
//   import <carpeta nueva> [n]  importa n notas y n/5 tareas en un vault vacío
//   limits <carpeta nueva>      lee carpetas con una sola nota, de 128 KB a 5 MB
if (args.Length < 2)
{
    Console.Error.WriteLine("Uso: generate <S|M|L|XL> <carpeta> [bytes] | services <carpeta> [read|search|editor|rename|kanban] | import <carpeta nueva> [n] | limits <carpeta nueva>");
    return 2;
}

switch (args[0])
{
    case "generate":
        var watch = System.Diagnostics.Stopwatch.StartNew();
        VaultGenerator.Generate(VaultProfile.Parse(args[1]), Path.GetFullPath(args[2]), int.Parse(args.ElementAtOrDefault(3) ?? int.MaxValue.ToString()));
        Console.WriteLine($"Vault {args[1]} en {args[2]}: {watch.Elapsed.TotalSeconds:0.0} s");
        return 0;
    case "services":
        ServiceBenchmarks.Run(Path.GetFullPath(args[1]), args.ElementAtOrDefault(2));
        return 0;
    case "import":
        ServiceBenchmarks.Import(Path.GetFullPath(args[1]), int.Parse(args.ElementAtOrDefault(2) ?? "5000"));
        return 0;
    case "limits":
        ServiceBenchmarks.Limits(Path.GetFullPath(args[1]));
        return 0;
    default:
        Console.Error.WriteLine($"Orden desconocida: {args[0]}");
        return 2;
}
