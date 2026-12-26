using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AmphetamineNet.Services;

/// <summary>Validate again at the desktop boundary, including callers that bypass the stdio schemas.</summary>
internal sealed record AgentArguments(Guid? RequestId = null, Guid? LeaseId = null, string? Label = null,
    string? Mode = null, int? Minutes = null, string? Until = null, int? Pid = null, string? Profile = null,
    bool? Display = null, bool? Lid = null, bool? OnlyOnMains = null)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    internal static AgentArguments? Parse(AgentCall call)
    {
        if (call.Client == Guid.Empty || call.Arguments.ValueKind != JsonValueKind.Object)
        {
            return null;
        }
        foreach (var field in call.Arguments.EnumerateObject())
        {
            if (field.Value.ValueKind == JsonValueKind.Null)
            {
                return null;
            }
        }
        try
        {
            var args = call.Arguments.Deserialize<AgentArguments>(Options);
            return args is not null && args.ValidFor(call.Tool) ? args : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private bool ValidFor(string tool)
    {
        if (RequestId == Guid.Empty || LeaseId == Guid.Empty)
        {
            return false;
        }
        var flags = Display.HasValue || Lid.HasValue || OnlyOnMains.HasValue;
        var modes = (Minutes.HasValue ? 1 : 0) + (Pid.HasValue ? 1 : 0) +
            (Until is null ? 0 : 1) + (Profile is null ? 0 : 1);
        if (tool == "awake_acquire" || (tool == "awake_update" && Mode is not null))
        {
            var replacing = tool == "awake_update";
            return RequestId.HasValue && LeaseId.HasValue == replacing && (Label is null || !replacing && IsText(Label, 60)) &&
                modes == (Mode == "indefinite" ? 0 : 1) && Mode switch
                {
                    "indefinite" => true,
                    "timer" => Minutes is >= 1 and <= SessionProfile.MaximumMinutes,
                    "until" => Deadline.HasValue,
                    "process" => Pid > 0,
                    "profile" => !flags && !string.IsNullOrWhiteSpace(Profile),
                    _ => false,
                };
        }

        return modes == 0 && Mode is null && Label is null && tool switch
        {
            "awake_profiles" => !flags && !LeaseId.HasValue && !RequestId.HasValue,
            "awake_status" => !flags && !RequestId.HasValue,
            "awake_update" => flags && LeaseId.HasValue && !RequestId.HasValue,
            "awake_extend" => !flags && LeaseId.HasValue && RequestId.HasValue,
            "awake_release" => !flags && LeaseId.HasValue && !RequestId.HasValue,
            _ => false,
        };
    }

    [JsonIgnore]
    internal DateTimeOffset? Deadline
    {
        get
        {
            if (Until is not { Length: >= 20 and <= 35 } text ||
                !(text.EndsWith('Z') || text[^6] is '+' or '-'))
            {
                return null;
            }
            return DateTimeOffset.TryParseExact(text, ["yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;
        }
    }

    private static bool IsText(string value, int limit) =>
        value.Length <= limit && !string.IsNullOrWhiteSpace(value) && !value.Any(c =>
            char.IsControl(c) || char.GetUnicodeCategory(c) is UnicodeCategory.Format or
                UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);
}
