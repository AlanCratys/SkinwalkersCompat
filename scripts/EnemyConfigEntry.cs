namespace SkinwalkersCompat
{
    using BepInEx.Configuration;
    using System;
    using System.Text;

    public class EnemyConfigEntry
    {
        public Type EnemyType;
        public ConfigEntry<bool> configEntry;
        public string cleanedName;

        private readonly bool defaultValue;

        public EnemyConfigEntry(Type type)
        {
            EnemyType = type;
            cleanedName = GetNameForType(type);
            defaultValue = GetDefaultValue(type);
        }

        public void SetConfigEntry(ConfigFile configFile, string sectionName, string description = "")
        {
            string resolvedDescription = string.IsNullOrEmpty(description)
                ? GetDefaultDescription(EnemyType, cleanedName)
                : description;
            configEntry = configFile.Bind(sectionName, cleanedName, defaultValue, resolvedDescription);
        }

        private static string GetDefaultDescription(Type type, string englishName)
        {
            string chineseName = GetChineseNameForType(type);
            if (!string.IsNullOrEmpty(chineseName))
            {
                return $"Allow {englishName} ({chineseName}) to mimic player voices.\n[中文] 开启后允许「{chineseName}」模仿玩家语音，关闭后禁用该怪物模仿（联机同步时跟随房主配置，客机关闭 Sync With Host 时使用本机配置）。";
            }

            return $"Allow {englishName} to mimic player voices.\n[中文] 开启后允许 {englishName} 模仿玩家语音，关闭后禁用该怪物模仿（联机同步时跟随房主配置，客机关闭 Sync With Host 时使用本机配置）。";
        }

        private static string GetChineseNameForType(Type type)
        {
            return type.Name switch
            {
                nameof(BaboonBirdAI) => "狒狒鹰",
                nameof(ClaySurgeonAI) => "理发师",
                nameof(FlowermanAI) => "小黑",
                nameof(SandSpiderAI) => "蜘蛛",
                nameof(ButlerEnemyAI) => "管家",
                nameof(ButlerBeesEnemyAI) => "管家蜂",
                nameof(CadaverBloomAI) => "尸花",
                nameof(CadaverGrowthAI) => "尸菌",
                nameof(SpringManAI) => "弹簧头",
                nameof(RedLocustBees) => "电路蜂",
                nameof(SandWormAI) => "利维坦/沙虫",
                nameof(MouthDogAI) => "无眼犬",
                nameof(ForestGiantAI) => "森林巨人",
                nameof(DressGirlAI) => "小女孩",
                nameof(GiantKiwiAI) => "巨型啄木鸟",
                nameof(HoarderBugAI) => "囤积虫",
                nameof(BlobAI) => "史莱姆",
                nameof(JesterAI) => "小丑",
                nameof(BushWolfEnemy) => "绑架狐",
                nameof(LassoManAI) => "套索人",
                nameof(CaveDwellerAI) => "食人虫/宝宝",
                nameof(DoublewingAI) => "鳐鱼",
                nameof(MaskedPlayerEnemy) => "面具人",
                nameof(NutcrackerEnemyAI) => "胡桃夹子",
                nameof(RadMechAI) => "机甲/旧鸟",
                nameof(PumaAI) => "菲奥帕兽",
                nameof(DocileLocustBeesAI) => "蝗虫群",
                nameof(CentipedeAI) => "抱脸虫",
                nameof(PufferAI) => "孢子蜥蜴",
                nameof(StingrayAI) => "死水黏鱼",
                nameof(CrawlerAI) => "半身鱼",
                nameof(FlowerSnakeEnemy) => "郁金香蛇",
                _ => string.Empty
            };
        }

        private string GetNameForType(Type type)
        {
            return type.Name switch
            {
                nameof(BaboonBirdAI) => "Baboon Hawk",
                nameof(ClaySurgeonAI) => "Barber",
                nameof(FlowermanAI) => "Bracken",
                nameof(SandSpiderAI) => "Bunker Spider",
                nameof(ButlerEnemyAI) => "Butler",
                nameof(ButlerBeesEnemyAI) => "Butler Bees",
                nameof(CadaverBloomAI) => "Cadaver Bloom",
                nameof(CadaverGrowthAI) => "Cadaver Growth",
                nameof(SpringManAI) => "Coil-Head",
                nameof(RedLocustBees) => "Circuit Bees",
                nameof(SandWormAI) => "Earth Leviathan",
                nameof(MouthDogAI) => "Eyeless Dog",
                nameof(ForestGiantAI) => "Forest Keeper",
                nameof(DressGirlAI) => "Ghost Girl",
                nameof(GiantKiwiAI) => "Giant Sapsucker",
                nameof(HoarderBugAI) => "Hoarding Bug",
                nameof(BlobAI) => "Hydrogere",
                nameof(JesterAI) => "Jester",
                nameof(BushWolfEnemy) => "Kidnapper Fox",
                nameof(LassoManAI) => "Lasso Man",
                nameof(CaveDwellerAI) => "Maneater",
                nameof(DoublewingAI) => "Manticoil",
                nameof(MaskedPlayerEnemy) => "Masked",
                nameof(NutcrackerEnemyAI) => "Nutcracker",
                nameof(RadMechAI) => "Old Bird",
                nameof(PumaAI) => "Puma",
                nameof(DocileLocustBeesAI) => "Roaming Locusts",
                nameof(CentipedeAI) => "Snare Flea",
                nameof(PufferAI) => "Spore Lizard",
                nameof(StingrayAI) => "Stingray",
                nameof(CrawlerAI) => "Thumper",
                nameof(FlowerSnakeEnemy) => "Tulip Snake",
                _ => GetFixedEnemyName(type.Name)
            };
        }

        private string GetFixedEnemyName(string name)
        {
            StringBuilder stringBuilder = new StringBuilder(name);
            stringBuilder.Replace("AI", "");
            stringBuilder.Replace("Enemy", "");

            string cleaned = stringBuilder.ToString();
            if (string.IsNullOrEmpty(cleaned))
            {
                return name;
            }

            stringBuilder = new StringBuilder();
            stringBuilder.Append(cleaned[0]);

            for (int i = 1; i < cleaned.Length; i++)
            {
                if (char.IsUpper(cleaned[i]))
                {
                    stringBuilder.Append(' ');
                }
                stringBuilder.Append(cleaned[i]);
            }

            return stringBuilder.ToString();
        }

        private bool GetDefaultValue(Type type)
        {
            switch (type.Name)
            {
                case nameof(DoublewingAI):
                case nameof(DocileLocustBeesAI):
                    return false;
                default:
                    return true;
            }
        }
    }
}
