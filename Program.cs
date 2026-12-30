using SPT_FairBotHealth;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

void Check(bool ok, string name) { if (!ok) throw new Exception("FAIL: "+name); Console.WriteLine("PASS: "+name); }
bool Reject(string json) { try { FairBotHealthConfig.Parse(json); return false; } catch (InvalidDataException) { return true; } catch (System.Text.Json.JsonException) { return true; } }
var metadata = new ModMetadata();
var sem = new SPTarkov.Common.Semver.Implementations.SemanticVersioningSemVer();
Check(sem.Satisfies(new SemanticVersioning.Version("5.0.1"),metadata.SptVersion),"SPT 5.0.1 accepted");
Check(!sem.Satisfies(new SemanticVersioning.Version("4.1.2"),metadata.SptVersion) && !sem.Satisfies(new SemanticVersioning.Version("5.0.0"),metadata.SptVersion) && !sem.Satisfies(new SemanticVersioning.Version("5.0.2"),metadata.SptVersion),"untested versions excluded");
var config = FairBotHealthConfig.Parse(File.ReadAllText(args[0]));
Check(config.Enabled && config.GlobalMultiplier == 1 && !config.VerboseLogging,"shipped JSONC parses; quiet console");
foreach (var role in new[] {"bosskilla","followerbigpipe","bosspovadyr","followerpovadyrphantom","tagillahelperagro"})
    Check(config.Excludes(role),"Boss Nerf protected: "+role);
foreach (var role in new[] {"assault","pmcusec","pmcbear","pmcbot","exusec"})
    Check(!config.Excludes(role),"ordinary bot eligible: "+role);
Check(!(config with { ExcludeBossesAndFollowers=false }).Excludes("bosskilla"),"original all-bot mode");
Check((config with { AdditionalExcludedBotTypes=["PMCusec"] }).Excludes("pmcusec"),"custom exclusion case-insensitive");
Check(Reject("""{"GlobalMultiplier":0}""") && Reject("""{"GlobalMultiplier":1,"BodyPartMultipliers":{"Head":1}}""") && Reject("""{"BodyPartMultipliers":{"Chest":1}}"""),"invalid configuration rejected");
Check(FairBotHealthConfig.Parse("""{"BodyPartMultipliers":{"Chest":1,"Head":1,"Stomach":0.8,"LeftLeg":1,"RightLeg":1,"LeftArm":1,"RightArm":1}}""").BodyPartMultipliers!.Stomach==0.8,"per-limb mode");
var hp = new MinMax<double>(100,200);
var weak = new MinMax<double>(20,30);
var part = new BodyPart { Chest=hp, Head=weak, Stomach=hp, LeftLeg=hp, RightLeg=hp, LeftArm=hp, RightArm=hp };
var bot = new BotType { BotHealth=new BotTypeHealth { BodyParts=[part,part], Energy=new(100,100) }, BotInventory=new BotTypeInventory() };
var capped=HealthAdjustment.Apply(bot,new(85,35,70,65,65,60,60));
var body=capped.BotHealth.BodyParts.First();
Check(body.Chest.Min==85 && body.Chest.Max==85 && body.Stomach.Min==70 && body.LeftArm.Min==60 && body.LeftLeg.Min==65,"original cap semantics");
Check(body.Head.Min==20 && body.Head.Max==20,"never increases existing minimum");
Check(capped.BotHealth.BodyParts.Count()==2,"all body variants");
Check(hp.Min==100 && hp.Max==200 && weak.Max==30,"shared input unchanged");
Check(ReferenceEquals(capped.BotInventory,bot.BotInventory) && ReferenceEquals(capped.BotDifficulty,bot.BotDifficulty) && ReferenceEquals(capped.BotHealth.Energy,bot.BotHealth.Energy),"loot, AI and non-limb health unchanged");
Console.WriteLine("ALL TESTS PASSED");
