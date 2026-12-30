// Adapted from Fair Bot Health by waldfee, MIT.
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace SPT_FairBotHealth;

public sealed record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.waldfee.spt.fairbothealth";
    public string Name { get; init; } = "Fair Bot Health (SPT 5 port)";
    public string Author { get; init; } = "waldfee";
    public List<string>? Contributors { get; init; } = ["SPT 5.0.1 port"];
    public SemanticVersioning.Version Version { get; init; } = new("1.0.3");
    public SemanticVersioning.Range SptVersion { get; init; } = new(">=5.0.1 <=5.0.1");
    public bool HasPrepatcher { get; init; } = false;
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; }
    public string License { get; init; } = "MIT";
}

public static class HealthAdjustment
{
    public sealed record Caps(double Chest, double Head, double Stomach, double LeftLeg, double RightLeg, double LeftArm, double RightArm)
    {
        public void Validate()
        {
            if (new[] { Chest, Head, Stomach, LeftLeg, RightLeg, LeftArm, RightArm }.Any(v => !double.IsFinite(v) || v <= 0))
                throw new InvalidDataException("Invalid body-part health cap.");
        }
    }

    // Same cap semantics as original: min(existing minimum, player maximum × multiplier).
    // New copy, so other roles sharing this template stay untouched.
    public static MinMax<double> Cap(MinMax<double> hp, double limit)
    {
        if (hp == null || !double.IsFinite(hp.Min) || !double.IsFinite(hp.Max) || hp.Min < 0 || hp.Max < hp.Min)
            throw new InvalidDataException("Invalid bot HP range.");
        double value = Math.Min(hp.Min, limit);
        return hp with { Min = value, Max = value };
    }

    public static BotType Apply(BotType bot, Caps caps)
    {
        caps.Validate();
        if (bot.BotHealth?.BodyParts == null) throw new InvalidDataException("Missing body parts.");
        var bodies = bot.BotHealth.BodyParts.Select(p => p with
        {
            Chest = Cap(p.Chest, caps.Chest),
            Head = Cap(p.Head, caps.Head),
            Stomach = Cap(p.Stomach, caps.Stomach),
            LeftLeg = Cap(p.LeftLeg, caps.LeftLeg),
            RightLeg = Cap(p.RightLeg, caps.RightLeg),
            LeftArm = Cap(p.LeftArm, caps.LeftArm),
            RightArm = Cap(p.RightArm, caps.RightArm)
        }).ToList();
        if (bodies.Count == 0) throw new InvalidDataException("Empty body part list.");
        return bot with { BotHealth = bot.BotHealth with { BodyParts = bodies } };
    }
}

[Injectable(TypePriority = OnLoadOrder.PostLoad + 999)]
public sealed class BossFairnessMod(
    ISptLogger<BossFairnessMod> logger,
    GlobalTable globalTable,
    BotTable botTable) : IOnLoad
{
    private bool applied;
    private const string Prefix = "[FairBotHealth] ";

    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (applied) return;
        try
        {
            var path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(BossFairnessMod).Assembly.Location)!, "Config", "config.jsonc");
            var config = FairBotHealthConfig.Parse(await File.ReadAllTextAsync(path, cancellationToken));
            if (!config.Enabled) { logger.Info(Prefix + "Disabled."); return; }

            var playerHealth = globalTable.Configuration.Health.ProfileHealthSettings.BodyPartsSettings;
            var parts = config.BodyPartMultipliers;
            double m = config.GlobalMultiplier ?? 1;
            var caps = new HealthAdjustment.Caps(
                playerHealth.Chest.Maximum * (parts?.Chest ?? m),
                playerHealth.Head.Maximum * (parts?.Head ?? m),
                playerHealth.Stomach.Maximum * (parts?.Stomach ?? m),
                playerHealth.LeftLeg.Maximum * (parts?.LeftLeg ?? m),
                playerHealth.RightLeg.Maximum * (parts?.RightLeg ?? m),
                playerHealth.LeftArm.Maximum * (parts?.LeftArm ?? m),
                playerHealth.RightArm.Maximum * (parts?.RightArm ?? m));
            caps.Validate();
            var pending = new Dictionary<string, BotType>();
            int excluded = 0, invalid = 0;
            foreach (var (role, bot) in botTable.Types)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (config.Excludes(role)) { excluded++; continue; }
                if (bot == null) { invalid++; continue; }
                try
                {
                    pending[role] = HealthAdjustment.Apply(bot, caps);
                    if (config.VerboseLogging) logger.Info(Prefix + "Prepared " + role);
                }
                catch (Exception ex) when (ex is InvalidDataException or NullReferenceException)
                {
                    invalid++;
                    if (config.VerboseLogging) logger.Warning(Prefix + role + ": " + ex.Message);
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var (role, bot) in pending) botTable.Types[role] = bot;
            applied = true;
            if (invalid > 0) logger.Warning(Prefix + $"Skipped {invalid} invalid/missing health templates.");
            logger.Success(Prefix + $"Applied to {pending.Count} bot templates; excluded {excluded}.");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            logger.Error(Prefix + "No changes applied; check Config/config.jsonc.", ex);
        }
    }
}
