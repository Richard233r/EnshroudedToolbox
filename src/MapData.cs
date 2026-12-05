using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;

namespace ItemViewer
{
    // 地图标记（来自 wiki.gg 原站 DataMaps 数据）：坐标为 0~1 归一化值。
    internal sealed class MapMarker
    {
        internal string Group;
        internal double X;
        internal double Y;
        internal string Label;
        internal string Article;
    }

    // 地图标记分组：中文名、图标、所属板块与全部标记。
    internal sealed class MapGroup
    {
        internal string Key;
        internal string Title;
        internal string IconKey;
        internal string Section;
        internal readonly List<MapMarker> Markers = new List<MapMarker>();

        internal BitmapImage Icon { get { return MapData.Icon(IconKey); } }
    }

    // 地图筛选板块（左侧栏一级分组）。
    internal sealed class MapSection
    {
        internal string Title;
        internal readonly List<MapGroup> Groups = new List<MapGroup>();
    }

    internal static class MapData
    {
        private static readonly Dictionary<string, string> Titles = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Ancient_Spire", "古代尖塔" },
            { "Cinder_Fast_Travel", "灰烬摇篮快速旅行" },
            { "Flame_Shrine", "火焰神社" },
            { "Sun_Temple", "太阳神殿" },
            { "Night_Sanctum", "夜之圣所" },
            { "Ancient_Vault", "古代金库" },
            { "Ancient_Obelisk", "古代方尖碑" },
            { "Elixir_Well", "灵药井" },
            { "Shroud_Root", "裹尸布根" },
            { "Balefire", "贝尔弗雷" },
            { "Hollow_Halls", "空心大厅" },
            { "Gem_Forge", "宝石锻造厂" },
            { "Village", "村庄" },
            { "Camp", "营地" },
            { "Farm", "农场" },
            { "Mine", "矿场" },
            { "Enemy_Camp", "敌营" },
            { "Shroud_Lair", "裹尸布巢穴" },
            { "Hidden_Temple", "杂项地牢" },
            { "Tomb", "隐秘墓穴" },
            { "Cave_Passage", "洞穴通道" },
            { "Named_Area", "命名区域" },
            { "LoreGeneral", "文献 · 通识" },
            { "LoreAncientsandtheFlame", "文献 · 古人与火焰" },
            { "LoreTheShroudElixirandElixirWell", "文献 · 裹尸布与灵药" },
            { "LoreScavengers", "文献 · 拾荒者" },
            { "LoreVukahandWildlife", "文献 · 乌卡与野兽" },
            { "LoreNoblesandHistory", "文献 · 贵族与历史" },
            { "LoreRevelwood", "文献 · 欢庆林地" },
            { "LoreNomadHighlands", "文献 · 游牧高地" },
            { "LoreKindlewastes", "文献 · 燃烬荒野" },
            { "LoreHollow", "文献 · 空洞" },
            { "LoreAlbaneveSummits", "文献 · 阿尔巴雪峰" },
            { "LoreVeilwaterBasin", "文献 · 面纱盆地" },
            { "LoreDrak", "文献 · 德拉克" },
            { "Physical_Inscription", "实体碑文" },
            { "Lore_Acquisition", "文献获取点" },
            { "QuestLocation", "任务地点" },
            { "Fossil", "化石" },
            { "Music_Sheet", "乐谱" },
            { "QueenPikemeadStatuePiece", "派克米德女王雕像碎片" },
            { "AlchemistWallHanging", "炼金术士挂毯" },
            { "CyclopsSkeleton", "独眼巨人遗骸" },
            { "WallTapestry", "墙面挂毯" },
            { "DragonsMapPiece", "龙的地图片" },
            { "DrakRelief", "德拉克浮雕" },
            { "Fixed_Other", "固定物品来源" },
            { "Fixed_Equipment", "固定装备来源" },
            { "Fixed_Weapons", "固定武器来源" },
            { "Fixed_Building", "固定建筑与解锁来源" },
            { "Fixed_Instruments", "固定乐器来源" },
            { "Miniature_Model", "灰烬谷微缩模型" },
            { "Painting", "画作" },
            { "Meteorite", "陨石" },
            { "Hollow_Artifact", "空洞遗物" },
            { "Orrery", "星象仪" },
            { "FlameMosaic", "火焰马赛克" }
        };

        private static readonly Dictionary<string, string> Icons = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Ancient_Spire", "ancient-spire" },
            { "Cinder_Fast_Travel", "ancient-spire" },
            { "Flame_Shrine", "flame-shrine" },
            { "Sun_Temple", "sun-temple" },
            { "Night_Sanctum", "night-sanctum" },
            { "Ancient_Vault", "ancient-vault" },
            { "Ancient_Obelisk", "ancient-obelisk" },
            { "Elixir_Well", "elixir-well" },
            { "Shroud_Root", "shroud-root" },
            { "Balefire", "balefire" },
            { "Hollow_Halls", "hollow-halls" },
            { "Gem_Forge", "gem-forge" },
            { "Village", "village" },
            { "Camp", "camp" },
            { "Farm", "farm" },
            { "Mine", "mine" },
            { "Enemy_Camp", "enemy-camp" },
            { "Shroud_Lair", "shroud-lair" },
            { "Hidden_Temple", "sun-temple" },
            { "Tomb", "tomb" },
            { "Cave_Passage", "cave-passage" },
            { "Named_Area", "village" },
            { "Physical_Inscription", "lore" },
            { "Lore_Acquisition", "lore" },
            { "QuestLocation", "quest-marker" },
            { "Fossil", "big-ammonite" },
            { "Music_Sheet", "music-sheet" },
            { "QueenPikemeadStatuePiece", "queen-pikemead" },
            { "AlchemistWallHanging", "alchemist-hanging" },
            { "CyclopsSkeleton", "cyclops-torso" },
            { "WallTapestry", "wall-tapestry" },
            { "DragonsMapPiece", "ony-map-piece" },
            { "DrakRelief", "drak-relief" },
            { "Fixed_Other", "quest-marker" },
            { "Fixed_Equipment", "farmer-hat" },
            { "Fixed_Weapons", "fenrig-axe" },
            { "Fixed_Building", "masonry-tools" },
            { "Fixed_Instruments", "lute" },
            { "Miniature_Model", "springlands-miniature" },
            { "Painting", "fleeting-memory" },
            { "Meteorite", "chondrite" },
            { "Hollow_Artifact", "dark-crystal" },
            { "Orrery", "inner-orrery" },
            { "FlameMosaic", "flame-mosaic" }
        };

        private const string LoreIcon = "lore";

        private static readonly string[] LandmarkKeys =
        {
            "Ancient_Spire", "Cinder_Fast_Travel", "Flame_Shrine", "Sun_Temple", "Night_Sanctum",
            "Ancient_Vault", "Ancient_Obelisk", "Elixir_Well", "Shroud_Root", "Balefire",
            "Hollow_Halls", "Gem_Forge"
        };

        private static readonly string[] SiteKeys =
        {
            "Village", "Camp", "Farm", "Mine", "Enemy_Camp", "Shroud_Lair",
            "Hidden_Temple", "Tomb", "Cave_Passage", "Named_Area"
        };

        private static readonly string[] LoreKeys =
        {
            "LoreGeneral", "LoreAncientsandtheFlame", "LoreTheShroudElixirandElixirWell", "LoreScavengers",
            "LoreVukahandWildlife", "LoreNoblesandHistory", "LoreRevelwood", "LoreNomadHighlands",
            "LoreKindlewastes", "LoreHollow", "LoreAlbaneveSummits", "LoreVeilwaterBasin", "LoreDrak",
            "Physical_Inscription", "Lore_Acquisition"
        };

        private static readonly string[] CollectibleKeys =
        {
            "Fossil", "Music_Sheet", "QueenPikemeadStatuePiece", "AlchemistWallHanging", "CyclopsSkeleton",
            "WallTapestry", "DragonsMapPiece", "DrakRelief", "Miniature_Model", "Painting",
            "Meteorite", "Hollow_Artifact", "Orrery", "FlameMosaic"
        };

        private static readonly string[] FixedKeys =
        {
            "Fixed_Other", "Fixed_Equipment", "Fixed_Weapons", "Fixed_Building", "Fixed_Instruments"
        };

        private static readonly Dictionary<string, BitmapImage> iconCache = new Dictionary<string, BitmapImage>(StringComparer.Ordinal);
        private static List<MapGroup> groups;
        private static List<MapSection> sections;

        internal static List<MapSection> Sections
        {
            get
            {
                if (sections == null) Build();
                return sections;
            }
        }

        internal static List<MapGroup> Groups
        {
            get
            {
                if (groups == null) Build();
                return groups;
            }
        }

        internal static BitmapImage Icon(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            BitmapImage cached;
            if (iconCache.TryGetValue(key, out cached)) return cached;
            var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Assets.icons.markers." + key + ".png");
            if (stream == null) { iconCache[key] = null; return null; }
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = stream;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            iconCache[key] = bitmap;
            return bitmap;
        }

        private static void Build()
        {
            groups = new List<MapGroup>();
            sections = new List<MapSection>();
            var byKey = new Dictionary<string, MapGroup>(StringComparer.Ordinal);

            var map = new Dictionary<string, MapGroup>(StringComparer.Ordinal);
            foreach (var pair in Titles)
            {
                var group = new MapGroup { Key = pair.Key, Title = pair.Value };
                string iconKey;
                if (Icons.TryGetValue(pair.Key, out iconKey)) group.IconKey = iconKey;
                else if (pair.Key.StartsWith("Lore", StringComparison.Ordinal)) group.IconKey = LoreIcon;
                else group.IconKey = LoreIcon;
                byKey[pair.Key] = group;
                map[pair.Key] = group;
            }

            var assembly = Assembly.GetExecutingAssembly();
            var stream = assembly.GetManifestResourceStream("Assets.maps.markers.tsv");
            if (stream != null)
            {
                using (var reader = new StreamReader(stream, System.Text.Encoding.UTF8))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (line.Length == 0) continue;
                        var parts = line.Split('\t');
                        if (parts.Length < 5) continue;
                        MapGroup group;
                        if (!map.TryGetValue(parts[0], out group)) continue;
                        double x, y;
                        if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out x)) continue;
                        if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) continue;
                        group.Markers.Add(new MapMarker
                        {
                            Group = parts[0],
                            X = x,
                            Y = y,
                            Label = parts[3],
                            Article = parts[4]
                        });
                    }
                }
            }

            AddSection("地标与传送", LandmarkKeys, map, true);
            AddSection("据点与区域", SiteKeys, map, true);
            AddSection("任务", new[] { "QuestLocation" }, map, true);
            AddSection("文献", LoreKeys, map, false);
            AddSection("藏品", CollectibleKeys, map, false);
            AddSection("固定来源", FixedKeys, map, false);

            foreach (var section in sections)
            {
                foreach (var group in section.Groups) groups.Add(group);
            }
            // 未被板块覆盖的分组兜底追加，保证数据完整。
            foreach (var group in map.Values)
            {
                if (!groups.Contains(group)) { groups.Add(group); sections[0].Groups.Add(group); }
            }
        }

        private static void AddSection(string title, string[] keys, Dictionary<string, MapGroup> map, bool defaultOn)
        {
            var section = new MapSection { Title = title };
            foreach (var key in keys)
            {
                MapGroup group;
                if (!map.TryGetValue(key, out group)) continue;
                if (group.Markers.Count == 0) continue;
                group.Section = title;
                section.Groups.Add(group);
            }
            if (section.Groups.Count > 0)
            {
                sections.Add(section);
                if (defaultOn) defaults.Add(section);
            }
        }

        private static readonly List<MapSection> defaults = new List<MapSection>();

        internal static bool IsDefaultOn(MapGroup group)
        {
            if (Sections == null) return false;
            foreach (var section in defaults)
            {
                if (section.Groups.Contains(group)) return true;
            }
            return false;
        }

        internal static int TotalMarkers
        {
            get
            {
                int total = 0;
                foreach (var group in Groups) total += group.Markers.Count;
                return total;
            }
        }
    }
}
