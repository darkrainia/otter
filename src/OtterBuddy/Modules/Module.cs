using System.Windows;

namespace OtterBuddy.Modules;

/// <summary>Ein Eintrag der Seitenleiste mit eigener Ansicht.</summary>
abstract class Module(App app)
{
    protected App App => app;
    protected Core.Store Store => app.Store;

    public abstract string Id { get; }
    public abstract string Title { get; }
    public abstract string Sub { get; }
    public abstract string Glyph { get; }
    /// <summary>Kleine Zahl in der Seitenleiste.</summary>
    public virtual string? Badge => null;

    /// <summary>Baut die Ansicht beim Auswählen neu auf.</summary>
    public abstract FrameworkElement Open();
    /// <summary>Daten haben sich geändert. Eingabefelder dabei nicht anfassen.</summary>
    public virtual void Refresh() { }
    /// <summary>Jede Sekunde, solange sichtbar.</summary>
    public virtual void Tick() { }
    public virtual void Focus() { }
}
