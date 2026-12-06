namespace Kmila.Shared.Services.Ui;

/// <summary>
/// A short, friendly date for lists (Inicio, Proyectos): «Hoy», «Ayer», «3 d», or the date in the
/// person's language. The full timestamp goes in the element's title.
/// </summary>
public static class RelativeDate
{
    /// <summary>
    /// <paramref name="when"/> relative to <paramref name="now"/>. <see cref="DateTime.MinValue"/> (a
    /// project whose folder is missing on disk) is «—», never «0001-01-01».
    /// </summary>
    public static string Format(DateTime when, DateTime now, Traductor t)
    {
        if (when == DateTime.MinValue) return "—";
        if (when.Date == now.Date) return t.T("DATE_TODAY");
        if (when.Date == now.Date.AddDays(-1)) return t.T("DATE_YESTERDAY");
        var days = (now.Date - when.Date).Days;
        if (days is > 1 and < 7) return $"{days}{t.T("DATE_DAYS_SHORT")}";
        return when.ToString("d", t.Culture);
    }
}
