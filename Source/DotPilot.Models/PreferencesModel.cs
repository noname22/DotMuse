namespace DotPilot.Models;

public class PreferencesModel : ObservableModel
{
    public double FontSize { get; set => SetProperty(ref field, value); } = 14;
    public string FontFamily { get; set => SetProperty(ref field, value); } = "Cascadia Code";
    public bool WordWrap { get; set => SetProperty(ref field, value); }
    public bool ShowLineNumbers { get; set => SetProperty(ref field, value); } = true;
    public int TabSize { get; set => SetProperty(ref field, value); } = 4;
    public bool InsertSpaces { get; set => SetProperty(ref field, value); } = true;
}
