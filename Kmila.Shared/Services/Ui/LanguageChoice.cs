using Kmila.Shared.Data;
using Kmila.Shared.Models;

namespace Kmila.Shared.Services.Ui;

/// <summary>One interface language: its code and its own name («Español», «日本語»).</summary>
public sealed record LanguageOption(string Code, string NativeName)
{
    /// <summary>The BCP 47 tag for the <c>lang</c> attribute (Kmila's codes «ch» and «jp» are «zh» and «ja»).</summary>
    public string Tag => LanguageChoice.TagOf(Code);
}

/// <summary>
/// The interface language (UI1): the list to pick from and the switch. Before UI1 the
/// account menu and LanguageChanger each kept their own copy of the seven bundled languages,
/// which missed the packs the user imports; now both read <see cref="Traductor.AvailableLanguages"/>
/// through this service. Switching keeps the existing chain: the setting
/// <see cref="AppSettings.KEY_LANGUAGE"/> makes <see cref="Traductor"/> reload and the shell
/// re-render, and <c>kmilaSetDocsLang</c> moves Monaco's VHDL help to the same language.
/// </summary>
public sealed class LanguageChoice(Traductor traductor, ApplicationDbContext db, SafeJs js)
{
    /// <summary>Every language, bundled first, then the imported packs.</summary>
    public IReadOnlyList<LanguageOption> Options =>
        Traductor.AvailableLanguages.Select(kv => new LanguageOption(kv.Value, kv.Key)).ToList();

    /// <summary>The code of the language on screen.</summary>
    public string Current => traductor.Lang;

    /// <summary>The own name of the language on screen.</summary>
    public string CurrentName => Options.FirstOrDefault(o => o.Code == Current)?.NativeName ?? Current;

    /// <summary>The BCP 47 tag of a Kmila language code, for <c>lang</c> attributes.</summary>
    public static string TagOf(string code) => code switch
    {
        "ch" => "zh",
        "jp" => "ja",
        _ => code,
    };

    /// <summary>Switches the interface to <paramref name="code"/>.</summary>
    public async Task SetAsync(string code)
    {
        if (code == Current) return;
        // Settings writes log their own failure and never throw (ApplicationDbContext).
        await db.SetSettingAsync(AppSettings.KEY_LANGUAGE, code);
        await js.TryInvokeVoidAsync("kmilaSetDocsLang", code);
    }
}
