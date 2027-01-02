using System.Globalization;
using System.Text.RegularExpressions;
using Nitrox.Server.Subnautica.Models.Commands.ArgConverters.Core;

namespace Nitrox.Server.Subnautica.Models.Commands.ArgConverters;

internal sealed partial class StringToTimeSpanArgConverter(ILogger<StringToTimeSpanArgConverter> logger) : IArgConverter<string, TimeSpan>
{
    private readonly ILogger<StringToTimeSpanArgConverter> logger = logger;

    [GeneratedRegex(@"^(\d+\.?\d*)(s|m|h|d|w)$", RegexOptions.IgnoreCase)]
    private static partial Regex DurationRegex();

    public Task<ConvertResult> ConvertAsync(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Task.FromResult(ConvertResult.Fail());
        }
        TimeSpan? result = null;
        Match match = DurationRegex().Match(value);
        if (!match.Success)
        {
            // If an int/float, we require a unit postfix (like d for days or s for seconds).
            if (!float.TryParse(value, NumberFormatInfo.InvariantInfo, out _) && TimeSpan.TryParse(value, NumberFormatInfo.InvariantInfo, out TimeSpan parsed))
            {
                return Task.FromResult(ConvertResult.Ok(parsed));
            }
        }
        else
        {
            try
            {
                float amount = float.Parse(match.Groups[1].Value, NumberFormatInfo.InvariantInfo);
                result = match.Groups[2].Value.ToLowerInvariant() switch
                {
                    "s" => TimeSpan.FromSeconds(amount),
                    "m" => TimeSpan.FromMinutes(amount),
                    "h" => TimeSpan.FromHours(amount),
                    "d" => TimeSpan.FromDays(amount),
                    "w" => TimeSpan.FromDays(amount * 7),
                    _ => null
                };
            }
            catch (Exception ex)
            {
                logger.ZLogTrace(ex, $"Error trying to parse value '{match.Groups[1].Value}'");
                result = null;
            }
        }

        return Task.FromResult(result == null ? ConvertResult.Fail($"Invalid {nameof(TimeSpan)} '{value}'. Use a number followed by s/m/h/d/w (e.g. 7d)") : ConvertResult.Ok(result));
    }
}
