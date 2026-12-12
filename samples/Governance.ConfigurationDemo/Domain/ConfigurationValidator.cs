using Governance.Abstractions;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;

namespace Governance.ConfigurationDemo.Domain;

public sealed class ConfigurationValidator : IActionValidator<UpdateConfigurationValue>
{
    public ValidationResult<UpdateConfigurationValue> Validate(UpdateConfigurationValue p)
    {
        if (p.Environment is not ("development" or "production") || string.IsNullOrWhiteSpace(p.Key) || p.Key.Length > 128 || p.NewValue is null
|| p.NewValue.Length > 256
|| p.ExpectedVersion < 1)
        {
            return new(false, null, "", 0);
        }

        if (p.Key == "feature.new-search" && p.NewValue is not ("true" or "false"))
        {
            return new(false, null, "", 0);
        }

        if (p.Key == "limits.max-items")
        {
            if (!int.TryParse(p.NewValue, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)
|| n is < 1 or > 100)
            {
                return new(false, null, "", 0);
            }

            p = p with
            {
                NewValue = n.ToString(System.Globalization.CultureInfo.InvariantCulture)
            };
        }

        return new(true, p, p.Environment + "/" + p.Key, p.ExpectedVersion);
    }
}
