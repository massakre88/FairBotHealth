// Adapted from Fair Bot Health by waldfee, MIT.
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SPT_FairBotHealth;

public sealed record FairBotHealthConfig
{
    public bool Enabled { get; init; } = true;
    // Keep Boss Nerf's health settings untouched by default.
    public bool ExcludeBossesAndFollowers { get; init; } = true;
    public string[] AdditionalExcludedBotTypes { get; init; } = [];
    public bool VerboseLogging { get; init; }
    public double? GlobalMultiplier { get; init; }
    public BodyParts? BodyPartMultipliers { get; init; }

    public sealed record BodyParts
    {
        public double? Chest { get; init; }
        public double? Head { get; init; }
        public double? Stomach { get; init; }
        public double? LeftLeg { get; init; }
        public double? RightLeg { get; init; }
        public double? LeftArm { get; init; }
        public double? RightArm { get; init; }
        public double?[] All() => [Chest, Head, Stomach, LeftLeg, RightLeg, LeftArm, RightArm];
    }

    public static FairBotHealthConfig Parse(string json)
    {
        var config = JsonSerializer.Deserialize<FairBotHealthConfig>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        }) ?? throw new InvalidDataException("Config is null.");
        if (config.AdditionalExcludedBotTypes == null || config.AdditionalExcludedBotTypes.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("AdditionalExcludedBotTypes must contain non-empty role IDs.");
        if (!config.Enabled) return config;
        static bool Valid(double? v) => v.HasValue && double.IsFinite(v.Value) && v.Value >= 0.1 && v.Value <= 10;
        if (config.GlobalMultiplier.HasValue)
        {
            if (!Valid(config.GlobalMultiplier) || config.BodyPartMultipliers?.All().Any(v => v.HasValue) == true)
                throw new InvalidDataException("Use one valid GlobalMultiplier or all seven BodyPartMultipliers, not both.");
        }
        else if (config.BodyPartMultipliers == null || !config.BodyPartMultipliers.All().All(Valid))
            throw new InvalidDataException("Specify GlobalMultiplier or all seven BodyPartMultipliers (0.1–10).");
        return config;
    }

    public bool Excludes(string role) =>
        AdditionalExcludedBotTypes.Contains(role, StringComparer.OrdinalIgnoreCase) ||
        (ExcludeBossesAndFollowers &&
            (role.StartsWith("boss", StringComparison.OrdinalIgnoreCase) ||
             role.StartsWith("follower", StringComparison.OrdinalIgnoreCase) ||
             role.Equals("tagillahelperagro", StringComparison.OrdinalIgnoreCase)));
}
