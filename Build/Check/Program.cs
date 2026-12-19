using System.Reflection;
using System.Runtime.Loader;
using Hawks.Sr3mSnake;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Items;
using SPTarkov.Server.Core.Services.Modding;
using SPTarkov.Server.Core.Services.Modding.Custom;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Json;
using Path = System.IO.Path;
using SptCloner = SPTarkov.Server.Core.Utils.Cloners.FastCloner;

var runtime = Environment.GetEnvironmentVariable("SPT_RUNTIME") ?? throw new ArgumentException("Set SPT_RUNTIME to the SPT_Runtime directory.");
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    string path = Path.Combine(runtime, name.Name + ".dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
};
var json = new JsonUtil([new SptJsonConverterRegistrator()]);
var database = Path.Combine(runtime, "SPT_Data", "database", "templates");
var templates = new TemplateTable
{
    Items = json.DeserializeFromFile<Dictionary<MongoId, TemplateItem>>(Path.Combine(database, "items.json"))!,
    Handbook = json.DeserializeFromFile<HandbookBase>(Path.Combine(database, "handbook.json"))!,
    Prices = [],
    Character = [],
    CustomisationStorage = [],
    Prestige = null!,
    Quests = [],
    RepeatableQuests = null!,
    Customization = [],
    Dialogue = null!,
    Profiles = [],
    DefaultEquipmentPresets = [],
    Achievements = [],
    CustomAchievements = [],
    LocationServices = null!,
};
var locales = new LocaleTable { Global = [], Menu = [], Languages = [] };
var baseClasses = new ItemBaseClassService(NullLogger.Create<ItemBaseClassService>(), templates, null!);
var metadata = new ModMetadata();
var mods = new SptMod[] { new() { Assemblies = [typeof(SnakeFurniture).Assembly], Directory = ".", ModMetadata = metadata } };
var itemCache = new ModItemCacheService(NullLogger.Create<ModItemCacheService>(), mods);
var items = new CustomItemService(NullLogger.Create<CustomItemService>(), templates, locales, null!,
    null!, null!, baseClasses, itemCache, new SptCloner());

var sr3 = templates.Items[SnakeFurniture.Weapon].Properties!;
var donorStock = templates.Items["57c450252459772d28133253"].Properties!;
var nativeFilter = sr3.Slots!.Single(s => s.Name == "mod_handguard").Properties!.Filters!.First().Filter!;
var optFiles = new[] {
    ("688c86420e99e554a90c0fd6", "WTT-ContentBackport/db/CustomItems/Handguard_config.json"),
    ("69075ee9f4b1abd5ba0a1bb7", "Eco-Attachment-Emporium/db/CustomItems/SR_3M_handguard.json") };
foreach (var (id, file) in optFiles)
{
    var input = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(runtime, "user/mods", file)))!;
    var def = input[id]!;
    var donorId = def["itemTplToClone"]!.GetValue<string>();
    var donor = templates.Items[donorId];
    var p = new SptCloner().Clone(donor.Properties)!;
    var slotJson = def["overrideProperties"]!["Slots"]!.ToJsonString();
    p.Slots = json.Deserialize<List<Slot>>(slotJson);
    templates.Items[id] = donor with { Id = id, Properties = p };
    nativeFilter.Add(id);
}
await new SnakeFurniture(items, templates).OnLoadAsync(CancellationToken.None);
void Check(bool ok, string what) { if (!ok) throw new Exception(what); Console.WriteLine("PASS " + what); }
var stockFilter = sr3.Slots!.Single(s => s.Name == "mod_stock").Properties!.Filters!.Single().Filter!;
Check(stockFilter.Contains(SnakeFurniture.Wrapped) && stockFilter.Contains(SnakeFurniture.Bare), "two stock choices on the SR-3M");
Check(templates.Items[SnakeFurniture.Wrapped].Properties!.BlocksFolding == true && templates.Items[SnakeFurniture.Bare].Properties!.BlocksFolding == true && donorStock.BlocksFolding == false, "both Snake stocks block folding; native donor still folds");
Check(sr3.Foldable == true && sr3.FoldedSlot == "mod_stock", "native fold component uses stock slot");
var blockers = sr3.Slots!.Where(s => s.Name == "mod_mount_004" || s.Name == "mod_mount_000").SelectMany(s => s.Properties!.Filters!.SelectMany(f => f.Filter!)).Distinct().ToArray();
Check(blockers.All(id => templates.Items[id].Properties!.BlocksFolding == true), $"{blockers.Length} native dovetail blockers");
Check(sr3.Slots!.Single(s => s.Name == "mod_pistol_grip").Properties!.Filters!.Single().Filter!.Contains(SnakeFurniture.Grip), "Scorpius on SR-3M");
foreach (var (id, file) in optFiles)
    Check(templates.Items[id].Properties!.Slots!.Single(s => s.Name == "mod_foregrip").Properties!.Filters!.Single().Filter!.Contains(SnakeFurniture.Foregrip), $"RK-0 on {id}");
Check(nativeFilter.Contains(SnakeFurniture.Handguard), "Snake handguard on the SR-3M");
var rail = templates.Items[SnakeFurniture.Handguard].Properties!.Slots!.Single();
Check(rail.Name == "mod_foregrip" && rail.Parent == SnakeFurniture.Handguard && rail.Properties!.Filters!.Single().Filter!.SetEquals([SnakeFurniture.Foregrip, "5c1bc4812e22164bef5cfde7"]), "Snake handguard accepts both RK-0 grips");
Check(templates.Items["65144f546ddb773afa0e35e1"].Properties!.Slots!.Single().Name == "mod_mount", "original handguard keeps original mount");
Check(sr3.Slots!.Single(s => s.Name == "mod_muzzle").Properties!.Filters!.Single().Filter!.Contains(SnakeFurniture.Osprey), "Osprey on the SR-3M");
Check(!templates.Items[SnakeFurniture.Osprey].Properties!.Slots!.Any() && templates.Items["65144ff50e00edc79406836f"].Properties!.Slots!.Count() == 1, "only original suppressor keeps clamp mount");
var coverFilter = sr3.Slots!.Single(s => s.Name == "mod_reciever").Properties!.Filters!.Single().Filter!;
Check(coverFilter.Contains(SnakeFurniture.DustCover) && coverFilter.Contains("57c44f4f2459772d2c627113"), "Snake and original cover share the native slot");
const string pk06 = "57ae0171245977343c27bfcf";
var topRail = templates.Items[SnakeFurniture.SideMount].Properties!.Slots!.Single();
Check(topRail.Name == "mod_scope" && topRail.Parent == SnakeFurniture.SideMount && topRail.Properties!.Filters!.Single().Filter!.Contains(pk06), "Snake rail accepts BelOMO PK-06");
Check(sr3.Slots!.Single(s => s.Name == "mod_mount_000").Properties!.Filters!.Single().Filter!.Contains(SnakeFurniture.SideMount), "Snake rail on native SR-3M dovetail");
var buildIds = new[] { SnakeFurniture.Weapon, SnakeFurniture.DustCover, SnakeFurniture.Wrapped, SnakeFurniture.Grip, SnakeFurniture.Handguard, SnakeFurniture.Foregrip, SnakeFurniture.Osprey, SnakeFurniture.SideMount, pk06 };
var pull = templates.Items[SnakeFurniture.Mag45].Properties!;
var plain = templates.Items[SnakeFurniture.Mag45Plain].Properties!;
Check(pull.Ergonomics == -2 && plain.Ergonomics == -3 && templates.Items[SnakeFurniture.Mag22].Properties!.Ergonomics == -1.5, "ergonomics of all three magazines");
Check(pull.Cartridges!.Single().Id != plain.Cartridges!.Single().Id && pull.Prefab!.Path != plain.Prefab!.Path, "distinct magazine models and cartridge slots");
foreach (var (id, donor, capacity, donorCapacity) in new[] { (SnakeFurniture.Mag22, "57838f9f2459774a150289a0", 22, 20), (SnakeFurniture.Mag45, "5a9e81fba2750c00164f6b11", 45, 30), (SnakeFurniture.Mag45Plain, "5a9e81fba2750c00164f6b11", 45, 30) })
{
    foreach (var host in templates.Items.Values)
        foreach (var socket in host.Properties?.Slots ?? [])
        {
            if (socket.Name != "mod_magazine") continue;
            foreach (var rule in socket.Properties?.Filters ?? [])
                if (rule.Filter != null && rule.Filter.Contains(id) != rule.Filter.Contains(donor))
                    throw new Exception($"Compatibility mismatch: {host.Id} {id}");
        }
    Console.WriteLine(id + " hosts: " + string.Join(", ", templates.Items.Values.Where(h => h.Properties?.Slots?.Any(s => s.Name == "mod_magazine" && s.Properties?.Filters?.Any(f => f.Filter?.Contains(id) == true) == true) == true).Select(h => h.Name)));
    var mag = templates.Items[id].Properties!.Cartridges!.Single();
    var orig = templates.Items[donor].Properties!.Cartridges!.Single();
    Check(mag.Parent == id && mag.Id != orig.Id && mag.MaxCount == capacity && orig.MaxCount == donorCapacity && mag.Properties!.Filters!.Single().Filter!.SetEquals(orig.Properties!.Filters!.Single().Filter!), $"cartridge slot, {capacity}-round capacity and ammo for {id}");
    Check(sr3.Slots!.Single(s => s.Name == "mod_magazine").Properties!.Filters!.Single().Filter!.Contains(id), "SR-3M accepts " + id);
    var ids = buildIds.Append(id).ToArray();
    Check(ids.All(t => (templates.Items[t].Properties!.ConflictingItems ?? []).All(c => !ids.Contains(c.ToString()))), "complete PK-06 build with " + id);
}
Check(buildIds.All(id => (templates.Items[id].Properties!.ConflictingItems ?? []).All(conflict => !buildIds.Contains(conflict.ToString()))), "complete wrapped build has no item conflicts");
foreach (var id in new[] { SnakeFurniture.Wrapped, SnakeFurniture.Bare, SnakeFurniture.Grip, SnakeFurniture.Foregrip, SnakeFurniture.Handguard, SnakeFurniture.Osprey, SnakeFurniture.DustCover, SnakeFurniture.Mag22, SnakeFurniture.Mag45, SnakeFurniture.Mag45Plain, SnakeFurniture.SideMount })
{
    Check(templates.Handbook.Items.Any(x => x.Id == id) && templates.Items[id].Properties!.CanSellOnRagfair == true, "handbook and flea " + id);
}
public class NullLogger : DispatchProxy
{
    public static ISptLogger<T> Create<T>() => DispatchProxy.Create<ISptLogger<T>, NullLogger>();
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        targetMethod!.ReturnType == typeof(bool) ? false : null;
}
