using SettingsSensei.Core.Hardware;

namespace SettingsSensei.App.ViewModels;

public enum HardwareField { Cpu, Gpu, Vram, Ram, Resolution, Refresh }

/// <summary>One line on the "Your hardware" screen.</summary>
public sealed class HardwareRowViewModel : ObservableObject
{
    private string _value = "";
    private ValueSource _source;
    private bool _isEditing;
    private string _editText = "";
    private string? _error;

    public HardwareRowViewModel(HardwareField field, string label, IReadOnlyList<string> options)
    {
        Field = field;
        Label = label;
        Options = options;
    }

    public HardwareField Field { get; }
    public string Label { get; }
    public IReadOnlyList<string> Options { get; }

    public string Value { get => _value; private set => Set(ref _value, value); }

    public ValueSource Source
    {
        get => _source;
        private set
        {
            if (!Set(ref _source, value)) return;
            Raise(nameof(SourceText));
            Raise(nameof(IsMissing));
            Raise(nameof(IsUserValue));
        }
    }

    public string SourceText => Source switch
    {
        ValueSource.Scanned => "Found by scan",
        ValueSource.User => "Set by you",
        _ => "Not found - select your part",
    };

    public bool IsMissing => Source == ValueSource.NotFound;
    public bool IsUserValue => Source == ValueSource.User;

    public bool IsEditing { get => _isEditing; set => Set(ref _isEditing, value); }
    public string EditText { get => _editText; set { Set(ref _editText, value); Error = null; } }
    public string? Error { get => _error; set => Set(ref _error, value); }

    public void Show(string? value, ValueSource source)
    {
        Value = source == ValueSource.NotFound || string.IsNullOrWhiteSpace(value) ? "—" : value;
        Source = source;
    }

    public void BeginEdit()
    {
        EditText = Source == ValueSource.NotFound ? "" : Value;
        Error = null;
        IsEditing = true;
    }
}
