using Material.Icons;

namespace DotPilot.Models.Extensions;

public static class DiagnosticItemModelExtensions
{
    extension(DiagnosticItemModel model)
    {
        public string SeverityColor => model.Severity switch
        {
            DiagnosticSeverity.Error => "#F14C4C",
            DiagnosticSeverity.Warning => "#CCA700",
            _ => "#3794FF"
        };

        public MaterialIconKind SeverityIcon => model.Severity switch
        {
            DiagnosticSeverity.Error => MaterialIconKind.AlertCircle,
            DiagnosticSeverity.Warning => MaterialIconKind.Alert,
            _ => MaterialIconKind.Information
        };
    }
}
