using System.Collections.Generic;
using Wpf.Ui.Controls;

namespace ItemViewer
{
    // 目录条目：列表页中可展示的一个页面 / 物品 / 怪物 / 任务 / 群系等。
    public sealed class CatalogEntry
    {
        public string Name;        // 英文原名（游戏内名称）
        public string Chinese;     // 中文释义
        public string Subcategory;  // 所属子分类标签（阵营 / 职业 / 群系等）
        public string Region;       // 来源群系/区域（可空）
        public string Note;         // 补充说明（可空）
        public string Description;  // 详情描述（可空，后续补充）
        public string Url;          // 站外链接（可空）
        public double? MapX;         // 地图归一化横坐标 0~1（可空）
        public double? MapY;         // 地图归一化纵坐标 0~1（可空）
        public string MapIcon;       // 标注图标符号键（可空）

        public CatalogEntry(string name, string chinese, string subcategory, string region = "", string note = "", string description = "", string url = "", double? mapX = null, double? mapY = null, string mapIcon = "")
        {
            Name = name;
            Chinese = chinese;
            Subcategory = subcategory;
            Region = region;
            Note = note;
            Description = description;
            Url = url;
            MapX = mapX;
            MapY = mapY;
            MapIcon = mapIcon;
        }
    }

    // 大类：侧栏一级导航项，对应一个通用列表页。
    public sealed class CatalogCategory
    {
        public string Id;
        public string Title;
        public string TitleEn;
        public string Description;
        public SymbolRegular Icon;
        public List<CatalogEntry> Entries;

        public CatalogCategory(string id, string title, string titleEn, string description, SymbolRegular icon, List<CatalogEntry> entries)
        {
            Id = id;
            Title = title;
            TitleEn = titleEn;
            Description = description;
            Icon = icon;
            Entries = entries;
        }
    }

    // 静态目录：依据 enshrouded.wiki.gg 归类出的分类体系整理。
    public static class Catalog
    {
        public static IReadOnlyList<CatalogCategory> Categories { get; } = Build();

        public static CatalogCategory Find(string id)
        {
            foreach (var category in Categories)
                if (category.Id == id) return category;
            return null;
        }

        // 一条命中结果：所属大类 + 条目本身。
        public sealed class Hit
        {
            public CatalogCategory Category;
            public CatalogEntry Entry;
            public Hit(CatalogCategory category, CatalogEntry entry)
            {
                Category = category;
                Entry = entry;
            }
        }

        // 跨分类全局检索：匹配英文名、中文名、子分类、备注。
        public static List<Hit> SearchAll(string keyword)
        {
            var result = new List<Hit>();
            if (string.IsNullOrWhiteSpace(keyword)) return result;
            var key = keyword.Trim().ToLowerInvariant();
            foreach (var category in Categories)
            {
                foreach (var entry in category.Entries)
                {
                    if (Matches(entry, key))
                        result.Add(new Hit(category, entry));
                }
            }
            return result;
        }

        private static bool Matches(CatalogEntry entry, string key)
        {
            return (entry.Name != null && entry.Name.ToLowerInvariant().Contains(key))
                || (entry.Chinese != null && entry.Chinese.ToLowerInvariant().Contains(key))
                || (entry.Subcategory != null && entry.Subcategory.ToLowerInvariant().Contains(key))
                || (entry.Region != null && entry.Region.ToLowerInvariant().Contains(key))
                || (entry.Note != null && entry.Note.ToLowerInvariant().Contains(key));
        }

        private static List<CatalogCategory> Build()
        {
            var list = new List<CatalogCategory>();

            // 1. 世界
            list.Add(new CatalogCategory("world", "世界", "World",
                "世界机制、副本、传说、地图与全局设置入口。", SymbolRegular.Globe24, new List<CatalogEntry>
                {
                    new CatalogEntry("Gem Forge", "宝石熔炉", "世界入口"),
                    new CatalogEntry("Hollow Halls", "虚空大厅", "世界入口"),
                    new CatalogEntry("Night Sanctums", "夜间圣所", "世界入口"),
                    new CatalogEntry("Shroud Lairs", "迷雾巢穴", "世界入口"),
                    new CatalogEntry("Roadmap", "开发路线图", "世界入口"),
                    new CatalogEntry("Lore", "背景传说", "世界入口"),
                    new CatalogEntry("Map", "世界地图", "世界入口"),
                    new CatalogEntry("Achievements", "成就", "世界入口"),
                    new CatalogEntry("Bestiary", "怪物图鉴", "世界入口"),
                    new CatalogEntry("Collectibles", "可收集藏品", "世界入口"),
                    new CatalogEntry("World Settings", "世界设置", "世界入口"),
                }));

            // 2. 玩法
            list.Add(new CatalogCategory("gameplay", "玩法", "Gameplay",
                "生存、成长、采集、驯养与舒适度等系统说明。", SymbolRegular.Games24, new List<CatalogEntry>
                {
                    new CatalogEntry("Animal Husbandry", "畜牧驯养", "玩法系统"),
                    new CatalogEntry("Attributes", "属性加点", "玩法系统"),
                    new CatalogEntry("Fishing", "钓鱼", "玩法系统"),
                    new CatalogEntry("Seedlings", "种植幼苗", "玩法系统"),
                    new CatalogEntry("Comfort", "舒适度", "玩法系统"),
                    new CatalogEntry("Food", "食物料理", "玩法系统"),
                    new CatalogEntry("Storage", "储物容器", "玩法系统"),
                    new CatalogEntry("Building Blocks", "建筑构件", "玩法系统"),
                    new CatalogEntry("Decorations", "装饰物件", "玩法系统"),
                }));

            // 3. 制作
            list.Add(new CatalogCategory("crafting", "制作", "Crafting",
                "制作工作台、材料与配方计算器。", SymbolRegular.Wrench24, new List<CatalogEntry>
                {
                    new CatalogEntry("Crafting Stations", "制作工作台", "制作"),
                    new CatalogEntry("Crafting Materials", "制作材料", "制作"),
                    new CatalogEntry("Crafting Calculator", "制作计算器", "制作"),
                }));

            // 4. 建造与装饰
            list.Add(new CatalogCategory("building", "建造与装饰", "Building",
                "基地建造、火焰祭坛、舒适物件与装饰品目录。", SymbolRegular.Building24, new List<CatalogEntry>
                {
                    new CatalogEntry("Building", "建造系统", "建造装饰"),
                    new CatalogEntry("Collectibles", "可收集藏品", "建造装饰"),
                    new CatalogEntry("Comfort Items", "舒适物件", "建造装饰"),
                    new CatalogEntry("Decorations", "装饰品目录", "建造装饰"),
                    new CatalogEntry("Flame Altar", "火焰祭坛", "建造装饰"),
                }));

            // 5. 装备
            list.Add(new CatalogCategory("equipment", "装备", "Equipment",
                "武器、护甲、远程与魔法装备、消耗品与饰品。", SymbolRegular.Shield24, new List<CatalogEntry>
                {
                    new CatalogEntry("Weapons", "武器", "装备目录"),
                    new CatalogEntry("Armor", "护甲", "装备目录"),
                    new CatalogEntry("Arrows", "箭矢", "装备目录"),
                    new CatalogEntry("Shields", "盾牌", "装备目录"),
                    new CatalogEntry("Tools", "工具", "装备目录"),
                    new CatalogEntry("Gems", "宝石", "装备目录"),
                    new CatalogEntry("Spells", "法术", "装备目录"),
                    new CatalogEntry("Rings", "戒指", "装备目录"),
                    new CatalogEntry("Backpacks", "背包", "装备目录"),
                    new CatalogEntry("Gliders", "滑翔翼", "装备目录"),
                    new CatalogEntry("Consumables", "消耗品", "装备目录"),
                    new CatalogEntry("Dyes", "染料", "装备目录"),
                    new CatalogEntry("Food", "食物", "装备目录"),
                }));

            // 6. 群系
            list.Add(new CatalogCategory("biomes", "群系", "Biomes",
                "埃姆贝尔维尔的七个生物群系区域。", SymbolRegular.TreeDeciduous24, new List<CatalogEntry>
                {
                    new CatalogEntry("Springlands", "春之原野", "群系"),
                    new CatalogEntry("Revelwood", "林畔荒野", "群系"),
                    new CatalogEntry("Nomad Highlands", "游牧高地", "群系"),
                    new CatalogEntry("Kindlewastes", "烬沙荒原", "群系"),
                    new CatalogEntry("Albaneve Summits", "雪境峰顶", "群系"),
                    new CatalogEntry("Veilwater Basin", "帷水盆地", "群系"),
                    new CatalogEntry("Cinder's Cradle", "余烬摇篮", "群系"),
                }));

            // 7. 图鉴
            var bestiary = new List<CatalogEntry>
            {
                // The Fell 堕落者
                new CatalogEntry("Fell Footsoldier", "堕落步兵", "The Fell 堕落者"),
                new CatalogEntry("Fell Berserker", "堕落狂战士", "The Fell 堕落者"),
                new CatalogEntry("Fell Scout", "堕落侦察兵", "The Fell 堕落者"),
                new CatalogEntry("Fell Banshee", "堕落女妖", "The Fell 堕落者"),
                new CatalogEntry("Fell Sporeseeker", "堕落寻孢者", "The Fell 堕落者"),
                new CatalogEntry("Fell Knight", "堕落骑士", "The Fell 堕落者"),
                new CatalogEntry("Fell Commander", "堕落指挥官", "The Fell 堕落者"),
                new CatalogEntry("Fell Black Knight", "堕落黑骑士", "The Fell 堕落者"),
                new CatalogEntry("Fell Crusader", "堕落十字军", "The Fell 堕落者"),
                new CatalogEntry("Fell Sentinel", "堕落哨兵", "The Fell 堕落者"),
                new CatalogEntry("Fell Shackled Banshee", "束缚堕落女妖", "The Fell 堕落者"),
                new CatalogEntry("Fell Thunderbrute", "堕落雷暴巨兽", "The Fell Boss"),
                new CatalogEntry("Fell Critter Queen", "堕落虫后", "The Fell Boss"),
                new CatalogEntry("Fell Sicklescythe", "堕落镰刃", "The Fell Boss"),
                new CatalogEntry("Fell Monstrosity", "堕落巨兽", "The Fell Boss"),
                new CatalogEntry("Fell Wispwyvern", "堕落幽光飞龙", "The Fell Boss"),
                new CatalogEntry("Fell Cyclops", "堕落独眼巨人", "The Fell Boss"),
                new CatalogEntry("Fell Dragon Youngling", "堕落幼龙", "The Fell Boss"),
                new CatalogEntry("Fell Armored Thunderbrute", "重甲堕落雷暴巨兽", "The Fell Boss"),
                new CatalogEntry("Fell Crimson Critter Queen", "赤红堕落虫后", "The Fell Boss"),
                new CatalogEntry("Fell Striker", "堕落突袭者", "The Fell Boss"),
                new CatalogEntry("Lord Vorgoth", "沃戈斯领主", "The Fell Boss"),
                new CatalogEntry("The Wanderer", "漫游者", "The Fell Boss"),

                // The Scavengers 拾荒者
                new CatalogEntry("Scavenger Scalper", "拾荒剥皮者", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Scrapgun", "拾荒碎炮", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Berserker", "拾荒狂战士", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Miner", "拾荒矿工", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Pyreblade", "拾荒焰刃", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Ballisteer", "拾荒弩手", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Blaster", "拾荒爆破手", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Bully", "拾荒恶霸", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Pyro", "拾荒纵火者", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Scab", "拾荒无赖", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Scrapshield", "拾荒碎盾", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Snow Sabertooth", "雪地剑齿虎", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Wolf", "拾荒狼", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Raven", "拾荒渡鸦", "The Scavengers 拾荒者"),
                new CatalogEntry("Scavenger Artificer", "拾荒工匠", "The Scavengers Boss"),
                new CatalogEntry("Scavenger Matron", "拾荒母体", "The Scavengers Boss"),
                new CatalogEntry("Scavenger Gorger Matron", "暴食母体", "The Scavengers Boss"),
                new CatalogEntry("Scavenger Grizzler Matron", "灰熊母体", "The Scavengers Boss"),
                new CatalogEntry("Scavenger Scattershot", "拾荒散弹手", "The Scavengers Boss"),
                new CatalogEntry("Scavenger Tyrant", "拾荒暴君", "The Scavengers Boss"),

                // The Vukah 武卡族
                new CatalogEntry("Vukah Warrior", "武卡战士", "The Vukah 武卡族"),
                new CatalogEntry("Vukah Ranger", "武卡游侠", "The Vukah 武卡族"),
                new CatalogEntry("Vukah Shaman", "武卡萨满", "The Vukah 武卡族"),
                new CatalogEntry("Vukah Berserker", "武卡狂战士", "The Vukah 武卡族"),
                new CatalogEntry("Vukah Beastmaster Shaman", "兽王萨满", "The Vukah 武卡族"),
                new CatalogEntry("Vukah Bonehunter", "猎骨者", "The Vukah 武卡族"),
                new CatalogEntry("Vukah Totem Shaman", "图腾萨满", "The Vukah 武卡族"),
                new CatalogEntry("Vukah Brawler", "武卡斗士", "The Vukah Boss"),

                // The Hollow 虚空亡灵
                new CatalogEntry("Hollow Wretch", "虚空不幸者", "The Hollow 虚空亡灵"),
                new CatalogEntry("Hollow Damned", "虚空受诅者", "The Hollow 虚空亡灵"),
                new CatalogEntry("Hollow Summoner", "虚空召唤者", "The Hollow 虚空亡灵"),
                new CatalogEntry("Hollow Reaper", "虚空收割者", "The Hollow 虚空亡灵"),
                new CatalogEntry("Hollow Hound", "虚空猎犬", "The Hollow 虚空亡灵"),
                new CatalogEntry("Hollow Skull", "虚空骷髅", "The Hollow 虚空亡灵"),
                new CatalogEntry("Hollow Necromancer", "虚空死灵法师", "The Hollow 虚空亡灵"),
                new CatalogEntry("Hollow Cyclops", "虚空独眼巨人", "The Hollow Boss"),
                new CatalogEntry("Hollow Titan", "虚空泰坦", "The Hollow Boss"),
                new CatalogEntry("Hollow Wispwyvern", "虚空幽光飞龙", "The Hollow Boss"),

                // The Drak 德拉卡族
                new CatalogEntry("Drak Broodwarden", "德拉卡育巢守卫", "The Drak 德拉卡族"),
                new CatalogEntry("Drak Hunter", "德拉卡猎手", "The Drak 德拉卡族"),
                new CatalogEntry("Drak Priest", "德拉卡祭司", "The Drak 德拉卡族"),
                new CatalogEntry("Drak Chieftain", "德拉卡酋长", "The Drak 德拉卡族"),
                new CatalogEntry("Drak Spearfisher", "德拉卡渔叉手", "The Drak 德拉卡族"),
                new CatalogEntry("Hydrak'Dal", "海德拉克达尔", "The Drak Boss"),

                // The Ancient Constructs 远古构造体
                new CatalogEntry("Ancient B.L.D.R. Construct", "远古 B.L.D.R. 构造体", "Ancient Constructs 构造体"),
                new CatalogEntry("Ancient C.R.T.R. Construct", "远古 C.R.T.R. 构造体", "Ancient Constructs 构造体"),
                new CatalogEntry("Ancient G.A.R.D. Construct", "远古 G.A.R.D. 构造体", "Ancient Constructs 构造体"),
                new CatalogEntry("Ancient G.T.H.R. Construct", "远古 G.T.H.R. 构造体", "Ancient Constructs 构造体"),
                new CatalogEntry("Ancient G.U.N.R. Construct", "远古 G.U.N.R. 构造体", "Ancient Constructs 构造体"),
                new CatalogEntry("Ancient M.I.N.R. Construct", "远古 M.I.N.R. 构造体", "Ancient Constructs 构造体"),
                new CatalogEntry("Ancient S.I.R.N. Construct", "远古 S.I.R.N. 构造体", "Ancient Constructs 构造体"),
                new CatalogEntry("Ancient S.P.D.R. Construct", "远古 S.P.D.R. 构造体", "Ancient Constructs Boss"),

                // Flora and Fauna 动植物
                new CatalogEntry("Vicious Vine", "恶毒藤蔓", "Flora 植物"),
                new CatalogEntry("Mushroom Crab", "蘑菇蟹", "Flora 植物"),
                new CatalogEntry("Bees", "蜜蜂", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Wolf", "狼", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Rat", "老鼠", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Bat", "蝙蝠", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Boar", "野猪", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Snapjaw", "鳄蜥", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Yellow Stinger", "黄刺蜂", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Wisp", "幽光灵", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Sabertooth Tiger", "剑齿虎", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Scorpion", "蝎子", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Draconian Vulture", "龙鹫", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Snow Leopard", "雪豹", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Frost Wisp", "冰霜幽光灵", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Whitewing Vulture", "白翼鹫", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Cyclops", "独眼巨人", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Crab", "螃蟹", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Water Reptile", "水栖爬兽", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Pink Stinger", "粉刺蜂", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Direwolf", "恐狼", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Flaming Scorpion", "烈焰蝎", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Raven", "渡鸦", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Spider", "蜘蛛", "Aggressive Fauna 攻击动物"),
                new CatalogEntry("Common Goat", "普通山羊", "Passive Fauna 被动动物"),
                new CatalogEntry("Hophare", "跳兔", "Passive Fauna 被动动物"),
                new CatalogEntry("Fae Deer", "仙灵鹿", "Passive Fauna 被动动物"),
                new CatalogEntry("Flightless Redtail", "无翼红尾鸟", "Passive Fauna 被动动物"),
                new CatalogEntry("Dune Armadillo", "沙丘犰狳", "Passive Fauna 被动动物"),
                new CatalogEntry("Round-Billed Sailer", "圆喙帆鸟", "Passive Fauna 被动动物"),
                new CatalogEntry("Frizzy Goat", "卷毛山羊", "Passive Fauna 被动动物"),
                new CatalogEntry("Yak", "牦牛", "Passive Fauna 被动动物"),
                new CatalogEntry("Capybara", "水豚", "Passive Fauna 被动动物"),
                new CatalogEntry("Baby Common Goat", "山羊幼崽", "Baby Animals 幼崽"),
                new CatalogEntry("Baby Hophare", "跳兔幼崽", "Baby Animals 幼崽"),
                new CatalogEntry("Baby Fae Deer", "仙灵鹿幼崽", "Baby Animals 幼崽"),
                new CatalogEntry("Baby Flightless Redtail", "红尾鸟幼崽", "Baby Animals 幼崽"),
                new CatalogEntry("Baby Dune Armadillo", "犰狳幼崽", "Baby Animals 幼崽"),
                new CatalogEntry("Baby Round-Billed Sailer", "帆鸟幼崽", "Baby Animals 幼崽"),
                new CatalogEntry("Baby Frizzy Goat", "卷毛山羊幼崽", "Baby Animals 幼崽"),
                new CatalogEntry("Baby Yak", "牦牛幼崽", "Baby Animals 幼崽"),
                new CatalogEntry("Baby Capybara", "水豚幼崽", "Baby Animals 幼崽"),
                new CatalogEntry("Tyger", "泰格", "Pets 宠物"),
                new CatalogEntry("Captain Whiskers", "胡须船长", "Pets 宠物"),
                new CatalogEntry("Sapphire", "萨菲儿", "Pets 宠物"),
                new CatalogEntry("Ruffles", "莱福斯", "Pets 宠物"),
                new CatalogEntry("Ikko", "伊科", "Pets 宠物"),
                new CatalogEntry("Pompom Jr.", "小蓬蓬", "Pets 宠物"),
                new CatalogEntry("Piglet", "小猪", "Pets 宠物"),
            };
            list.Add(new CatalogCategory("bestiary", "图鉴", "Bestiary",
                "按阵营归类的敌人、Boss、动植物与宠物。", SymbolRegular.AnimalPawPrint24, bestiary));

            // 8. 任务
            var quests = new List<CatalogEntry>
            {
                // The Flame 火焰主线
                new CatalogEntry("Claim A Spot For Your Base", "为基地选址", "The Flame 火焰主线"),
                new CatalogEntry("Find The Sleeping Survivor", "寻找沉睡的幸存者", "The Flame 火焰主线"),
                new CatalogEntry("Building Shelter", "搭建避难所", "The Flame 火焰主线"),
                new CatalogEntry("Making A Home", "安家立业", "The Flame 火焰主线"),
                new CatalogEntry("Spend A Skill Point", "消耗一个技能点", "The Flame 火焰主线"),
                new CatalogEntry("Flame Altar And Base Improvements (1)", "火焰祭坛与基地升级（一）", "The Flame 火焰主线"),
                new CatalogEntry("Fast Travel", "快速旅行", "The Flame 火焰主线"),
                new CatalogEntry("Hunter Becomes The Hunted", "猎手反成猎物", "The Flame 火焰主线"),
                new CatalogEntry("Powerful Alchemy", "强力炼金", "The Flame 火焰主线"),
                new CatalogEntry("A Story of Fire", "火焰之章", "The Flame 火焰主线"),
                new CatalogEntry("A Story of Rot", "腐朽之章", "The Flame 火焰主线"),
                new CatalogEntry("Flame Altar And Base Improvements (2)", "火焰祭坛与基地升级（二）", "The Flame 火焰主线"),
                new CatalogEntry("Bring Back The Pure Souls", "唤回纯净之魂", "The Flame 火焰主线"),
                new CatalogEntry("Illuminate The Night", "照亮黑夜", "The Flame 火焰主线"),
                new CatalogEntry("Increasing Your Follower Amount And Flame Level", "提升追随者数量与火焰等级", "The Flame 火焰主线"),
                new CatalogEntry("Follow The Melody", "追随旋律", "The Flame 火焰主线"),
                new CatalogEntry("Ignite The Snowy Mountaintops", "点燃雪顶之火", "The Flame 火焰主线"),
                new CatalogEntry("Ignite The Coldest Elixir Well", "点燃极寒灵药井", "The Flame 火焰主线"),
                new CatalogEntry("Slaying The Corrupted Beast", "斩杀腐化巨兽", "The Flame 火焰主线"),
                new CatalogEntry("Emerald Shores And Sanguine Seas", "翡翠海岸与绯红之海", "The Flame 火焰主线"),
                new CatalogEntry("A Lighthouse In Sunless Seas", "无光之海的灯塔", "The Flame 火焰主线"),
                new CatalogEntry("Veilwater Basin Flame Upgrade", "帷水盆地火焰升级", "The Flame 火焰主线"),
                new CatalogEntry("Crown Of Sorrow", "悲恸之冠", "The Flame 火焰主线"),
                new CatalogEntry("Land Of The Sky Islands", "天空群岛之地", "The Flame 火焰主线"),
                // NPC 分组（仅记录分组与任务数，具体任务名待补）
                new CatalogEntry("Oswald Anders", "铁匠奥斯瓦尔德", "NPC 任务", "", "共 16 个任务"),
                new CatalogEntry("Athalan Skree", "猎人阿萨兰", "NPC 任务", "", "共 15 个任务"),
                new CatalogEntry("Balthazar", "炼金巴尔萨泽", "NPC 任务", "", "共 17 个任务"),
                new CatalogEntry("Emily Fray", "农夫艾米莉", "NPC 任务", "", "共 15 个任务"),
                new CatalogEntry("Cade Hawthorn", "木匠凯德", "NPC 任务", "", "共 13 个任务"),
                new CatalogEntry("Alden Crowley", "奥尔登·克劳利", "NPC 任务", "", "共 7 个任务"),
                new CatalogEntry("Valory", "瓦洛里", "NPC 任务", "", "共 5 个任务"),
                new CatalogEntry("Mei-Yin Chen", "陈美吟", "NPC 任务", "", "共 2 个任务"),
                new CatalogEntry("Elio Ricci", "埃利奥·里奇", "NPC 任务", "", "共 4 个任务"),
                new CatalogEntry("Captain Melville Fontane", "梅尔维尔·方丹船长", "NPC 任务", "", "共 5 个任务"),
                new CatalogEntry("Loraine Crim", "洛兰·克里姆", "NPC 任务", "", "共 4 个任务"),
                // Lore 文献任务按群系
                new CatalogEntry("Springlands Lore Quests", "春之原野文献任务", "Lore 文献任务", "Springlands", "共 8 个"),
                new CatalogEntry("Revelwood Lore Quests", "林畔荒野文献任务", "Lore 文献任务", "Revelwood", "共 8 个"),
                new CatalogEntry("Nomad Highlands Lore Quests", "游牧高地文献任务", "Lore 文献任务", "Nomad Highlands", "共 4 个"),
                new CatalogEntry("Kindlewastes Lore Quests", "烬沙荒原文献任务", "Lore 文献任务", "Kindlewastes", "共 5 个"),
                new CatalogEntry("Albaneve Summits Lore Quests", "雪境峰顶文献任务", "Lore 文献任务", "Albaneve Summits", "共 8 个"),
                new CatalogEntry("Veilwater Basin Lore Quests", "帷水盆地文献任务", "Lore 文献任务", "Veilwater Basin", "共 4 个"),
                new CatalogEntry("Cinder's Cradle Lore Quests", "余烬摇篮文献任务", "Lore 文献任务", "Cinder's Cradle", "共 2 个"),
                new CatalogEntry("Other Lore Quests", "其他文献任务", "Lore 文献任务", "", "共 3 个"),
            };
            list.Add(new CatalogCategory("quests", "任务", "Quests",
                "主线火焰任务、NPC 支线与群系文献任务（共 169 个）。", SymbolRegular.Map24, quests));

            // 9. 藏品
            list.Add(new CatalogCategory("collectibles", "藏品", "Collectibles",
                "可收集并陈列于基地的藏品目录。", SymbolRegular.Box24, new List<CatalogEntry>
                {
                    new CatalogEntry("Fossils", "化石", "藏品类型"),
                    new CatalogEntry("Artifacts", "文物", "藏品类型"),
                    new CatalogEntry("Queen Pikemead Statue Pieces", "皮克米德女王雕像碎片", "藏品类型"),
                    new CatalogEntry("Alchemist's Wall Hanging", "炼金术士壁挂", "藏品类型"),
                    new CatalogEntry("Cyclops Skeleton", "独眼巨人骨架", "藏品类型"),
                    new CatalogEntry("Wall Tapestry", "挂毯", "藏品类型"),
                    new CatalogEntry("Flame Mosaic", "火焰马赛克", "藏品类型"),
                    new CatalogEntry("The Dragon's Map", "龙之地图", "藏品类型"),
                    new CatalogEntry("Drak Relief", "德拉卡浮雕", "藏品类型"),
                    new CatalogEntry("Orrey", "星象仪", "藏品类型"),
                    new CatalogEntry("Meteorites", "陨石", "藏品类型"),
                    new CatalogEntry("Paintings", "绘画", "藏品类型"),
                    new CatalogEntry("Embervale Miniature Model", "埃姆贝尔维尔微缩模型", "藏品类型"),
                }));

            // 10. 套装
            list.Add(new CatalogCategory("sets", "套装", "Sets",
                "成套护甲与外观装备目录（套装件数与属性待补）。", SymbolRegular.Diamond24, new List<CatalogEntry>
                {
                    new CatalogEntry("Ranger Set", "游侠套装", "轻甲/游侠", "", "头部、胸甲、手套、护腿、靴子"),
                    new CatalogEntry("Sage Set", "贤者套装", "轻甲/法师", "", "头部、胸甲、手套、护腿、靴子"),
                    new CatalogEntry("Soldier Set", "士兵套装", "重甲/战士", "", "头部、胸甲、手套、护腿、靴子"),
                    new CatalogEntry("Mage Sets", "法师套装", "轻甲/法师", "", "待补全"),
                    new CatalogEntry("Rogue Sets", "游侠套装", "轻甲/刺客", "", "待补全"),
                    new CatalogEntry("Warrior Sets", "战士套装", "重甲/坦克", "", "待补全"),
                    new CatalogEntry("Vanity Outfits", "外观服装", "外观", "", "节日与外观套装"),
                }));

            // 11. 幸存者
            list.Add(new CatalogCategory("survivors", "幸存者", "Survivors",
                "可招募的工匠、助手与村民及其解锁任务。", SymbolRegular.People24, new List<CatalogEntry>
                {
                    new CatalogEntry("Blacksmith", "铁匠", "工匠", "", "锻造武器与护甲"),
                    new CatalogEntry("Hunter", "猎人", "工匠", "", "制作远程装备"),
                    new CatalogEntry("Alchemist", "炼金师", "工匠", "", "药剂与材料加工"),
                    new CatalogEntry("Carpenter", "木匠", "工匠", "", "建筑构件与家具"),
                    new CatalogEntry("Farmer", "农夫", "工匠", "", "种植与畜牧"),
                    new CatalogEntry("Chef", "厨师", "工匠", "", "料理与食物"),
                    new CatalogEntry("Mason", "石匠", "工匠", "", "石材与建材"),
                    new CatalogEntry("Weaver", "织工", "工匠", "", "布料与护甲材料"),
                    new CatalogEntry("Tinker", "修补匠", "工匠", "", "工具与机关"),
                    new CatalogEntry("Followers", "追随者村民", "助手", "", "基地助手与随从"),
                }));

            // 12. 地图
            list.Add(new CatalogCategory("map", "地图", "Map",
                "世界地图、快速旅行点、祭坛与副本位置指引。", SymbolRegular.Map24, new List<CatalogEntry>
                {
                    new CatalogEntry("World Map", "世界地图", "地图", "", "埃姆贝尔维尔全境"),
                    new CatalogEntry("Fast Travel Points", "快速旅行点", "地图", "", "解锁后可传送"),
                    new CatalogEntry("Flame Altars", "火焰祭坛", "地图", "", "复活与传送锚点"),
                    new CatalogEntry("Dungeons & Lairs", "副本与巢穴", "地图", "", "虚空大厅、圣所、迷雾巢穴"),
                    new CatalogEntry("Boss Locations", "Boss 位置", "地图", "", "世界 Boss 刷新点"),
                }));

            // 13. 工具与社区
            list.Add(new CatalogCategory("external", "工具与社区", "Tools & Community",
                "第三方构筑/地图工具与官方、玩家社区入口。", SymbolRegular.Globe24, new List<CatalogEntry>
                {
                    new CatalogEntry("Base Relocator", "基地搬迁工具", "第三方工具", "", "重新规划基地布局"),
                    new CatalogEntry("Enshrouded Builds", "构筑方案站", "第三方工具", "", "职业配装与技能构筑"),
                    new CatalogEntry("3D Map", "三维地图", "第三方工具", "", "地形与资源标记"),
                    new CatalogEntry("Skill Tree", "技能树", "第三方工具", "", "技能加点模拟器"),
                    new CatalogEntry("Official Discord", "官方 Discord", "玩家社区", "", "官方交流频道"),
                    new CatalogEntry("Reddit", "Reddit 社区", "玩家社区", "", "r/Enshrouded"),
                    new CatalogEntry("LFG", "组队招募", "玩家社区", "", "寻找联机队友"),
                    new CatalogEntry("Feature Upvote", "功能建议", "反馈渠道", "", "向官方提交改进建议"),
                    new CatalogEntry("Report Bug", "反馈漏洞", "反馈渠道", "", "向官方上报问题"),
                }));

            // 14. 更新日志
            list.Add(new CatalogCategory("changelog", "更新日志", "Changelog",
                "游戏版本补丁与重大更新记录。", SymbolRegular.DocumentText24, new List<CatalogEntry>
                {
                    new CatalogEntry("Patch #13 v0.9.0.4", "补丁 #13 v0.9.0.4", "版本补丁", "", "2026-01-22，修复与平衡调整"),
                    new CatalogEntry("Wake of the Water Update", "水之苏醒更新", "重大更新", "", "新增群系、等级与装备"),
                    new CatalogEntry("Update 7", "第七更新", "重大更新", "", "大型版本内容"),
                    new CatalogEntry("Update 8", "第八更新", "重大更新", "", "开发中"),
                    new CatalogEntry("Version History", "版本历史", "版本补丁", "", "完整更新记录待补"),
                }));

            return list;
        }
    }
}
