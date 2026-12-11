using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;

namespace HandDeck.App.Localization;

/// <summary>Lokalizacja PL/EN z przełączaniem w locie (wiązanie do indeksera).</summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    private bool _pl;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Language => _pl ? "pl" : "en";

    /// <summary>Ustawienie: "auto" (język systemu), "pl" lub "en".</summary>
    public void SetLanguage(string setting)
    {
        var pl = setting switch
        {
            "pl" => true,
            "en" => false,
            _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl",
        };
        if (pl == _pl && PropertyChanged is not null) return;
        _pl = pl;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }

    public string this[string key] => Strings.Table.TryGetValue(key, out var v) ? (_pl ? v.pl : v.en) : key;

    /// <summary>Tłumaczy kod błędu walidacji makra (np. invalid_path); nieznany kod zwraca bez zmian.</summary>
    public string Error(string code) => Strings.Table.ContainsKey("err." + code) ? this["err." + code] : code;

    public string Format(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, this[key], args);
}

[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay };
        return binding.ProvideValue(serviceProvider);
    }
}
