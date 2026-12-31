namespace enki.Controls;

/// <summary>Estado que dibuja un <see cref="StatusMark"/> o un <see cref="InlineNotice"/>. Cada uno tiene su
/// propia forma, así que se distinguen sin el color.</summary>
public enum StatusKind
{
    /// <summary>Sin empezar o sin más que contar.</summary>
    Neutral,
    /// <summary>En marcha.</summary>
    Active,
    /// <summary>Terminado o guardado.</summary>
    Done,
    /// <summary>Pide atención.</summary>
    Warning,
    /// <summary>Ha fallado o está vencido.</summary>
    Error,
}
