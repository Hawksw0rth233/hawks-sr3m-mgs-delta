using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Items;
using SPTarkov.Server.Core.Services.Modding.Custom;

namespace Hawks.Sr3mSnake;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.hawks.sr3msnake";
    public string Name { get; init; } = "Hawks's SR-3M Metal Gear Solid Δ";
    public string Author { get; init; } = "Hawks";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("0.1.1");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~4.1.6");
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; }
    public string License { get; init; } = "Third-party game assets excluded";
    public bool HasPrepatcher { get; init; }
}

[Injectable(TypePriority = OnLoadOrder.TraderRegistration - 1)]
public sealed class SnakeFurniture(CustomItemService customItems, TemplateTable templates) : IOnLoad
{
    public const string Weapon = "651450ce0e00edc794068371";
    public const string Wrapped = "732c7e7047dbbceea4091351";
    public const string Bare = "732c7e7047dbbceea4091352";
    public const string Grip = "732c7e7047dbbceea4091353";
    public const string Foregrip = "732c7e7047dbbceea4091354";
    public const string Osprey = "732c7e7047dbbceea4091355";
    public const string Handguard = "732c7e7047dbbceea4091356";
    public const string DustCover = "732c7e7047dbbceea4091357";
    public const string Mag22 = "732c7e7047dbbceea4091358";
    public const string Mag45 = "732c7e7047dbbceea4091359";
    public const string Mag45Plain = "732c7e7047dbbceea409135b";
    public const string SideMount = "732c7e7047dbbceea409135a";
    private const string OriginalMag20 = "57838f9f2459774a150289a0";
    private const string OriginalMag30 = "5a9e81fba2750c00164f6b11";
    private const string OriginalMount = "67069c8cee8138ed2f05ad34";
    private const string NativeCover = "57c44f4f2459772d2c627113";
    private const string NativeSilencer = "65144ff50e00edc79406836f";
    private const string NativeHandguard = "65144f546ddb773afa0e35e1";
    private const string ValStock = "57c450252459772d28133253";
    private const string ValGrip = "6565b91666492762f5029c0b";
    private const string Rk0 = "5c1bc4812e22164bef5cfde7";
    private record Text(string Name, string ShortName, string Description);
    private record Part(string Id, string Donor, string Suffix, double Ergo, double Recoil, double Kg,
        int HandbookBenchmark, int FleaBenchmark, Text En, Text Ch, Text Jp);

    // Benchmarks use comparable parts at the same capacity and slot. Fixed local values
    // avoid making the crossover depend on the presence or load order of other mods.
    private static int CrossoverPrice(int benchmark) => (int)Math.Round(benchmark * 1.15 / 50) * 50;
    private static readonly Part[] Parts =
    [
        new(Mag22, OriginalMag20, "mag20", -1.5, 0, 0.2, 5999, 15873,
            new("VSS 9x39 22-round magazine (MGS Delta)", "VSS 22 Δ", "A cloth-wrapped VSS magazine from the MGS Delta crossover. It holds 22 rounds of 9x39 mm ammunition."),
            new("VSS 9×39 22发弹匣（潜龙谍影Δ）", "VSS 22发 Δ", "联动款 VSS 弹匣，外侧缠有布带，可容纳 22 发 9×39 毫米弹。"),
            new("VSS 9×39 22連マガジン（MGS Δ）", "VSS 22連 Δ", "外側に布を巻いたコラボ仕様のVSS用マガジン。9×39mm弾を22発装填できる。")),
        new(Mag45, OriginalMag30, "mag30", -2, 0, 0.34, 20051, 54284,
            new("VSS 9x39 45-round extended magazine with pull tab (MGS Delta)", "VSS 45 pull Δ", "An extended VSS magazine with a fabric pull tab at the base. It holds 45 rounds of 9x39 mm ammunition."),
            new("VSS 9×39 45发快拔扩容弹匣（潜龙谍影Δ）", "VSS 45发 快拔 Δ", "联动款 VSS 加长弹匣，底部装有织物快拔套，可容纳 45 发 9×39 毫米弹。"),
            new("VSS 9×39 45連ロングマガジン プルタブ付き（MGS Δ）", "VSS 45連 タブ Δ", "底部に布製のプルタブを備えたVSS用ロングマガジン。9×39mm弾を45発装填できる。")),
        new(Mag45Plain, OriginalMag30, "mag45_plain", -3, 0, 0.34, 20051, 54284,
            new("VSS 9x39 45-round extended magazine (MGS Delta)", "VSS 45 Δ", "The standard crossover extended magazine for the VSS, with an exposed baseplate. It holds 45 rounds of 9x39 mm ammunition."),
            new("VSS 9×39 45发扩容弹匣（潜龙谍影Δ）", "VSS 45发 Δ", "联动款 VSS 加长弹匣，底板外露，可容纳 45 发 9×39 毫米弹。"),
            new("VSS 9×39 45連ロングマガジン（MGS Δ）", "VSS 45連 Δ", "底板が露出したコラボ仕様のVSS用ロングマガジン。9×39mm弾を45発装填できる。")),
        new(SideMount, OriginalMount, "mount", 0, 0, 0.115, 1752, 22206,
            new("VSS dovetail optics mount (MGS Delta)", "VSS rail Δ", "A side mount from the crossover kit. Its open-sided frame carries a short optics rail above the receiver cover."),
            new("VSS 燕尾槽瞄具转接座（潜龙谍影Δ）", "VSS 侧轨 Δ", "联动套装的侧装瞄具座，镂空支架将一段短导轨托在机匣盖上方。"),
            new("VSS サイドレール用光学照準器マウント（MGS Δ）", "VSS マウント Δ", "機関部左側に取り付けるコラボ仕様のマウント。肉抜きされたフレームが機関部カバーの上で短い照準器レールを支える。")),
        new(Wrapped, ValStock, "wrapped", 15, -13, 0.32, 3111, 31643,
            new("Shadow Buffer Tube Stock (MGS Delta)", "Shadow Δ", "The crossover Shadow stock has two bands of cloth around its slim steel arms. Fixed open on the SR-3M, it favors handling over recoil control."),
            new("影袭托芯枪托（潜龙谍影Δ）", "影袭 Δ", "影袭枪托的两条钢制托臂上缠着两段布带。在 SR-3M 上固定展开，轻便易操控，抵消后坐力的能力则低于原配枪托。"),
            new("シャドウ・バッファーチューブストック（MGS Δ）", "シャドウ Δ", "細い鋼製アームの二か所に布を巻いたシャドウストック。SR-3Mでは展開位置で固定される。純正銃床より取り回しに優れるが、反動の抑制では劣る。")),
        new(Bare, ValStock, "bare", 15, -13, 0.3, 3111, 31643,
            new("Shadow Buffer Tube Stock, unwrapped (MGS Delta)", "Shadow bare Δ", "An unwrapped version of the crossover Shadow stock made for this SPT set. The exposed steel arms retain the wrapped model’s fixed position and handling."),
            new("影袭托芯枪托（去布带，潜龙谍影Δ）", "影袭 裸托 Δ", "本 SPT 套装以联动版影袭托芯枪托制成的去布带款。钢制托臂外露，固定展开，人机与后坐力表现和缠带款一致。"),
            new("シャドウ・バッファーチューブストック 布なし（MGS Δ）", "シャドウ 布なし Δ", "コラボ仕様のシャドウストックから布を外した、このSPTセット独自の仕様。鋼製アームは展開位置で固定され、操作性と反動補正は布巻き仕様と同じ。")),
        new(Grip, ValGrip, "grip", 7, 0, 0.21, 11120, 33688,
            new("Scorpio Rear Grip (MGS Delta)", "Scorpio Δ", "A cloth-wrapped Scorpio pistol grip with an open loop at the heel. The wrap covers the grip body and leaves the bottom loop exposed."),
            new("天蝎座后握把（潜龙谍影Δ）", "天蝎座 Δ", "天蝎座后握把的握持面包有织物，底部留出外露的镂空环。"),
            new("スコーピオ・リアグリップ（MGS Δ）", "スコーピオ Δ", "握りの部分を布で覆ったスコーピオ・リアグリップ。グリップ底部のループが露出している。")),
        new(Foregrip, Rk0, "rk0", 7, -2, 0.15, 15604, 26602,
            new("RK-0 Foregrip (MGS Delta)", "RK-0 Δ", "A short, ribbed RK-0 vertical grip for the lower rail of the tactical handguard."),
            new("RK-0前握把（潜龙谍影Δ）", "RK-0 Δ", "短小的 RK-0 垂直前握把，握持面带有横纹，安装在战术护木的下导轨上。"),
            new("RK-0 フォアグリップ（MGS Δ）", "RK-0 Δ", "タクティカルハンドガードの下部レールに装着する短い垂直グリップ。握りには横方向の溝が刻まれている。")),
        new(Osprey, NativeSilencer, "osprey", -4, -14, 0.6, 27543, 33660,
            new("SMG Echo Suppressor (MGS Delta)", "Echo Δ", "The Echo suppressor from the SR-3M crossover kit. Its cloth sleeve follows the flat-sided housing and bears the number 07."),
            new("冲锋枪回声消音器（潜龙谍影Δ）", "回声 Δ", "联动版回声消音器的外壳两侧扁平，外面包有贴合轮廓的布套，侧面印着 07。"),
            new("SMG エコーサプレッサー（MGS Δ）", "エコー Δ", "平らな側面に沿って布製カバーをかぶせたコラボ仕様のエコーサプレッサー。側面には「07」の番号が入る。")),
        new(DustCover, NativeCover, "cover", 2, 0, 0.2, 1620, 31664,
            new("SR-3M receiver cover (MGS Delta)", "SR-3M cover Δ", "The sand-colored cover from the crossover receiver, offered separately for the SR-3M. Four raised ribs and the LRA marking distinguish it from the standard cover."),
            new("SR-3M 机匣盖（潜龙谍影Δ）", "SR-3M 机匣盖 Δ", "从联动机匣单独拆出的沙色机匣盖，侧面保留四道凸筋和 LRA 压印。"),
            new("SR-3M 機関部カバー（MGS Δ）", "SR-3M カバー Δ", "コラボモデルの機関部から独立させた砂色のカバー。側面に四本の補強リブと「LRA」の刻印がある。")),
        new(Handguard, NativeHandguard, "handguard", 10, -2, 0.13, 6584, 22353,
            new("SR-3M tactical handguard (MGS Delta)", "SR-3M tac Δ", "The vented handguard from the Delta Force SR-3M Cast Steel Tactical Barrel assembly. This separate handguard retains the lower rail for an RK-0 grip."),
            new("SR-3M 战术护木（潜龙谍影Δ）", "SR-3M 战术 Δ", "取自 SR-3M 铸钢战术枪管组合的开孔护木。在本套装中可单独更换，下导轨可装 RK-0 前握把。"),
            new("SR-3M タクティカルハンドガード（MGS Δ）", "SR-3M 戦術 Δ", "SR-3M鋳鋼タクティカルバレルに付属する通気孔付きハンドガード。このセットでは単独で交換でき、下部レールにRK-0を装着できる。"))
    ];

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        foreach (var part in Parts)
        {
            var donor = templates.Items[part.Donor];
            var book = templates.Handbook.Items.Single(e => e.Id == donor.Id);
            var item = customItems.CreateItemFromClone(new NewItemFromCloneDetails
            {
                ItemTplToClone = donor.Id,
                NewId = part.Id,
                NewItemName = $"hawks_sr3m_snake_{part.Suffix}",
                ParentId = donor.Parent,
                HandbookParentId = book.ParentId,
                HandbookPriceRoubles = CrossoverPrice(part.HandbookBenchmark),
                FleaPriceRoubles = CrossoverPrice(part.FleaBenchmark),
                AddToHandbook = true,
                AddToFleaPriceDb = true,
                AddToWeaponShelf = false,
                Locales = new()
                {
                    ["en"] = new() { Name = part.En.Name, ShortName = part.En.ShortName, Description = part.En.Description },
                    ["ch"] = new() { Name = part.Ch.Name, ShortName = part.Ch.ShortName, Description = part.Ch.Description },
                    ["jp"] = new() { Name = part.Jp.Name, ShortName = part.Jp.ShortName, Description = part.Jp.Description }
                }
            });
            if (!item.Success) throw new InvalidDataException(string.Join(", ", item.Errors));
            var props = templates.Items[part.Id].Properties!;
            props.Prefab = props.Prefab! with { Path = $"hawks_sr3m_snake_{part.Suffix}.bundle" };
            props.Ergonomics = part.Ergo;
            props.Recoil = part.Recoil;
            props.Weight = part.Kg;
            props.CanSellOnRagfair = true;
            if (part.Id is Mag22 or Mag45 or Mag45Plain)
            {
                props.Cartridges = [props.Cartridges!.Single() with {
                    Id = part.Id switch {
                        Mag22 => "732c7e7047dbbceea4091362",
                        Mag45 => "732c7e7047dbbceea4091363",
                        _ => "732c7e7047dbbceea4091365"
                    }, Parent = part.Id,
                    MaxCount = part.Id == Mag22 ? 22 : 45 }];
            }
            if (part.Id == SideMount)
                props.Slots = [props.Slots!.Single(s => s.Name == "mod_scope") with {
                    Id = "732c7e7047dbbceea4091364", Parent = SideMount }];
            if (part.Id is Wrapped or Bare) props.BlocksFolding = true;
            if (part.Id == Osprey) props.Slots = [];
            if (part.Id == Handguard)
            {
                var lowerRail = props.Slots!.Single() with
                {
                    Id = "732c7e7047dbbceea4091361",
                    Parent = Handguard,
                    Name = "mod_foregrip"
                };
                lowerRail.Properties!.Filters!.Single().Filter = [Rk0, Foregrip];
                props.Slots = [lowerRail];
                props.ConflictingItems = [.. (props.ConflictingItems ?? []), "65329ebcc0d50d0c9204ace1", "6565c0c2ff7eb7070409084c"];
            }
            var reverseConflicts = templates.Items.Values.Where(t => t.Properties?.ConflictingItems?.Contains(donor.Id) == true)
                .Select(t => t.Id).ToArray();
            props.ConflictingItems = [.. (props.ConflictingItems ?? []).Concat(reverseConflicts).Distinct()];
        }
        var slots = templates.Items[Weapon].Properties!.Slots!;
        foreach (var slot in slots)
        {
            foreach (var filter in slot.Properties!.Filters!)
            {
                if (slot.Name == "mod_stock" && filter.Filter!.Contains(ValStock)) filter.Filter.UnionWith([Wrapped, Bare]);
                if (slot.Name == "mod_pistol_grip" && filter.Filter!.Contains(ValGrip)) filter.Filter.Add(Grip);
                if (slot.Name == "mod_muzzle" && filter.Filter!.Contains(NativeSilencer)) filter.Filter.Add(Osprey);
                if (slot.Name == "mod_reciever" && filter.Filter!.Contains(NativeCover)) filter.Filter.Add(DustCover);
                if (slot.Name == "mod_mount_000" && filter.Filter!.Contains(OriginalMount)) filter.Filter.Add(SideMount);
                if (slot.Name != "mod_handguard") continue;
                if (filter.Filter!.Contains(NativeHandguard)) filter.Filter.Add(Handguard);
                foreach (var handguard in filter.Filter!)
                {
                    if (!templates.Items.TryGetValue(handguard, out var item)) continue;
                    foreach (var rail in item.Properties?.Slots ?? [])
                        if (rail.Name == "mod_foregrip")
                            foreach (var allowed in rail.Properties!.Filters!)
                                if (allowed.Filter!.Contains(Rk0)) allowed.Filter.Add(Foregrip);
                }
            }
        }
        // Follow the native magazine accepted by each slot, including modded hosts.
        foreach (var host in templates.Items.Values)
            foreach (var slot in host.Properties?.Slots ?? [])
            {
                if (slot.Name != "mod_magazine") continue;
                foreach (var filter in slot.Properties?.Filters ?? [])
                {
                    var allowed = filter.Filter;
                    if (allowed == null) continue;
                    if (allowed.Contains(OriginalMag20)) allowed.Add(Mag22);
                    if (allowed.Contains(OriginalMag30)) allowed.UnionWith([Mag45, Mag45Plain]);
                }
            }
        return Task.CompletedTask;
    }
}
