using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

namespace KeyboardArmy
{
    /// Prototype of the whole game loop in one component. The scene needs only a
    /// camera and this component: every sprite and label is created at runtime.
    /// All tuning values are in the tables at the top of the class.
    public class KeyboardArmyPrototype : MonoBehaviour
    {
        // ---------- Tuning ----------

        enum SoldierType { Sword, Spear, Archer }
        enum EnemyKind { Goblin, Troll, Rider, Crossbowman, Knight, Castle, King }

        struct Stats
        {
            public string label;
            public float health, damage, speed, reach, size;
            public Color color;
            public Stats(string label, float health, float damage, float speed, float reach, float size, Color color)
            {
                this.label = label; this.health = health; this.damage = damage;
                this.speed = speed; this.reach = reach; this.size = size; this.color = color;
            }
        }

        // speed is pixels per second, reach is edge-to-edge pixels, on a 1600x900 canvas.
        static readonly Dictionary<SoldierType, Stats> SoldierStats = new Dictionary<SoldierType, Stats>
        {
            { SoldierType.Sword,  new Stats("Sw", 50, 50,  80,  20, 40, new Color(0.20f, 0.25f, 0.45f)) },
            { SoldierType.Spear,  new Stats("Sp", 40, 60,  80,  85, 40, new Color(0.15f, 0.40f, 0.35f)) },
            { SoldierType.Archer, new Stats("Ar", 30, 70,  45, 380, 40, new Color(0.45f, 0.30f, 0.15f)) },
        };

        static readonly Dictionary<EnemyKind, Stats> EnemyStats = new Dictionary<EnemyKind, Stats>
        {
            { EnemyKind.Goblin,      new Stats("Goblin",   270,  7, 110,   20,  34, new Color(0.55f, 0.12f, 0.12f)) },
            { EnemyKind.Troll,       new Stats("Troll",    900, 40,  35,   25,  80, new Color(0.40f, 0.08f, 0.08f)) },
            { EnemyKind.Rider,       new Stats("Rider",    500, 14, 220,   20,  46, new Color(0.30f, 0.05f, 0.20f)) },
            { EnemyKind.Crossbowman, new Stats("Crossbow", 160, 20,   0,  480,  38, new Color(0.60f, 0.25f, 0.10f)) },
            { EnemyKind.Knight,      new Stats("Knight",   400, 22,  60,   20,  50, new Color(0.22f, 0.22f, 0.30f)) },
            { EnemyKind.Castle,      new Stats("Castle",  1800, 22,   0, 5000, 150, new Color(0.25f, 0.22f, 0.22f)) },
            { EnemyKind.King,        new Stats("The King", 2600, 45,  30,   25,  90, new Color(0.10f, 0.09f, 0.08f)) },
        };

        // Art file name and drawn height for each unit. Files are in Resources/KeyboardArmy as name_a and name_b.
        static readonly string[] SoldierArt = { "sword", "spear", "archer" };
        static readonly float[] SoldierHeight = { 84f, 100f, 86f };
        static readonly Dictionary<EnemyKind, string> EnemyArt = new Dictionary<EnemyKind, string>
        {
            { EnemyKind.Goblin, "goblin" }, { EnemyKind.Troll, "troll" }, { EnemyKind.Rider, "rider" },
            { EnemyKind.Crossbowman, "crossbow" }, { EnemyKind.Knight, "knight" }, { EnemyKind.Castle, "castle" },
            { EnemyKind.King, "king" },
        };
        static readonly Dictionary<EnemyKind, float> EnemyHeight = new Dictionary<EnemyKind, float>
        {
            { EnemyKind.Goblin, 62f }, { EnemyKind.Troll, 150f }, { EnemyKind.Rider, 124f },
            { EnemyKind.Crossbowman, 64f }, { EnemyKind.Knight, 104f }, { EnemyKind.Castle, 170f },
            { EnemyKind.King, 240f },
        };

        // Matchup rules. These are what make the choice of team matter.
        static float KnightArrowResist = 0.35f;   // arrows do this fraction of damage to a knight
        static float ShieldBlock = 0.4f;          // sword-and-shield takes this fraction of ranged damage
        static float SpearVsRider = 2f;           // a spear does this much more damage to a rider
        static float RowScaling = 0.05f;          // enemies gain this much health and damage per map row
        static float KingScale = 0.6f;            // how much of the full map scaling the King and his guard get
        // Seconds between attacks. Everyone not listed attacks once per second.
        static float ArcherInterval = 1.8f, TrollInterval = 1.5f, CrossbowInterval = 1.5f;
        // Battle speed. Lower is slower: 0.5 makes every battle take twice as long without changing who wins.
        static float BattlePace = 0.4f;
        const float FastForward = 3f;             // speed while TAB is held
        const float RangedReach = 200f;           // anything reaching further than this counts as ranged
        const float HitFlash = 0.15f;             // how long a hit is shown, in battle time
        const float SpriteHeight = 84f;           // drawn height of a soldier sprite

        struct Encounter
        {
            public EnemyKind[] enemies; public int reward; public float scale;
            public Encounter(int reward, params EnemyKind[] enemies) { this.reward = reward; this.enemies = enemies; this.scale = 1f; }
        }

        // Possible skirmishes for each tier of the map, easiest first. Three map rows share a tier.
        static readonly EnemyKind[][][] SkirmishByRow =
        {
            new[] { new[] { EnemyKind.Goblin, EnemyKind.Goblin, EnemyKind.Goblin } },
            new[] { new[] { EnemyKind.Goblin, EnemyKind.Goblin, EnemyKind.Goblin, EnemyKind.Goblin }, new[] { EnemyKind.Troll } },
            new[] { new[] { EnemyKind.Goblin, EnemyKind.Troll }, new[] { EnemyKind.Knight, EnemyKind.Goblin } },
            new[] { new[] { EnemyKind.Goblin, EnemyKind.Rider, EnemyKind.Goblin }, new[] { EnemyKind.Crossbowman, EnemyKind.Goblin, EnemyKind.Crossbowman } },
            new[] { new[] { EnemyKind.Troll, EnemyKind.Knight }, new[] { EnemyKind.Rider, EnemyKind.Goblin, EnemyKind.Rider }, new[] { EnemyKind.Crossbowman, EnemyKind.Goblin, EnemyKind.Goblin, EnemyKind.Crossbowman } },
            new[] { new[] { EnemyKind.Troll, EnemyKind.Goblin, EnemyKind.Goblin, EnemyKind.Goblin }, new[] { EnemyKind.Knight, EnemyKind.Crossbowman, EnemyKind.Goblin }, new[] { EnemyKind.Goblin, EnemyKind.Rider, EnemyKind.Goblin, EnemyKind.Goblin } },
            new[] { new[] { EnemyKind.Troll, EnemyKind.Knight, EnemyKind.Rider }, new[] { EnemyKind.Crossbowman, EnemyKind.Knight, EnemyKind.Goblin, EnemyKind.Crossbowman } },
            new[] { new[] { EnemyKind.Rider, EnemyKind.Troll, EnemyKind.Rider }, new[] { EnemyKind.Knight, EnemyKind.Crossbowman, EnemyKind.Knight }, new[] { EnemyKind.Goblin, EnemyKind.Goblin, EnemyKind.Troll, EnemyKind.Goblin, EnemyKind.Goblin } },
            new[] { new[] { EnemyKind.Knight, EnemyKind.Troll, EnemyKind.Knight }, new[] { EnemyKind.Crossbowman, EnemyKind.Rider, EnemyKind.Rider, EnemyKind.Crossbowman } },
            new[] { new[] { EnemyKind.Troll, EnemyKind.Rider, EnemyKind.Troll }, new[] { EnemyKind.Crossbowman, EnemyKind.Knight, EnemyKind.Rider, EnemyKind.Crossbowman } },
        };
        const int MapRows = 30;                   // steps to the Cathedral
        const int MarketEvery = 6;                // every sixth row is a camp where every stop is a market
        static int Tier(int row) { return Mathf.Min(SkirmishByRow.Length - 1, row * SkirmishByRow.Length / MapRows); }
        static int SkirmishReward(int row) { return 10 + row; }
        static int CastleReward(int row) { return 25 + row * 3 / 2; }
        static readonly int[] UpgradeCosts = { 15, 25, 40, 60, 85, 115 };
        const float UpgradeStep = 0.2f;

        const float AttackInterval = 1f;
        const int StartingSlots = 5;
        const int MaxSlots = 9;
        const int RecruitCost = 10;
        static readonly int[] SlotCosts = { 25, 45, 70, 100 };

        static readonly string[] Names =
        {
            "Aldric", "Bram", "Cedric", "Doran", "Edmund", "Faron", "Gareth", "Hugo", "Ivo", "Jorin", "Kester", "Lucan",
            "Merek", "Nigel", "Osric", "Piers", "Quill", "Rowan", "Sorrel", "Tobias", "Ulric", "Vane", "Wystan", "Yorick",
            "Anselm", "Blaise", "Corwin", "Emeric", "Godric", "Halden", "Leofric", "Odo", "Roderic", "Segar", "Thane", "Wulf",
        };

        // ---------- Layout (1600x900 virtual canvas) ----------

        const float CanvasW = 1600, CanvasH = 900;
        const float KeySize = 64, KeyPitch = 74, BlockGap = 36, RowStagger = 20;
        const float KeyboardTop = 660;
        const float FrontRankY = 510, RankSpacing = 62, FormationSpacing = 90;
        const float EnemyY = 170, EnemySpacing = 130;

        static readonly string[] RowLetters = { "QWERTYUIO", "ASDFGHJKL", "ZXCVBNM,." };
        static readonly Key[][] RowKeys =
        {
            new[] { Key.Q, Key.W, Key.E, Key.R, Key.T, Key.Y, Key.U, Key.I, Key.O },
            new[] { Key.A, Key.S, Key.D, Key.F, Key.G, Key.H, Key.J, Key.K, Key.L },
            new[] { Key.Z, Key.X, Key.C, Key.V, Key.B, Key.N, Key.M, Key.Comma, Key.Period },
        };

        static readonly Color Parchment = new Color(0.91f, 0.74f, 0.49f);   // matches the background art
        static readonly Color Ink = new Color(0.10f, 0.09f, 0.08f);
        static readonly Color FaintInk = new Color(0.10f, 0.09f, 0.08f, 0.25f);

        // ---------- State ----------

        enum Phase { Map, Choosing, Fighting, Won, Lost, Market, GameOver, Ending }

        class Slot
        {
            public int row, col;
            public string letter;
            public Key key;
            public SoldierType type;
            public Vector2 keyPos;
            public bool occupied, deployed, cracked;
            public string name = "";
            public Vector2 soldierPos;
            public float pressedAt = -10f;
        }

        class Unit
        {
            public bool isSoldier, alive = true;
            public SoldierType soldierType;
            public EnemyKind enemyKind;
            public Slot slot;
            public Stats stats;
            public Vector2 pos;
            public float health, cooldown, flash, hurt, interval = 1f;
            public Vector2 flashTarget, hurtDir;
            public int seed;
            public float Radius => stats.size * 0.5f;
        }

        readonly List<Slot> slots = new List<Slot>();
        readonly List<Unit> units = new List<Unit>();
        Phase phase;
        int coins, maxDeployed, slotsBought;
        readonly int[] upgradeLevel = new int[3];
        float mapScroll, mapManualScroll;
        string message = "";
        Texture2D slashTexture;
        bool lastWon;
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();

        // ---------- Setup ----------

        void Start()
        {
            slashTexture = Art("slash");
            SetUpDrawing();
            BuildSlots();
            NewRun();
        }

        /// Art lives in Assets/_KeyboardArmy/Resources/KeyboardArmy. Missing art falls back to plain shapes.
        Texture2D Art(string name)
        {
            if (!art.TryGetValue(name, out Texture2D texture))
            {
                texture = Resources.Load<Texture2D>("KeyboardArmy/" + name);
                art[name] = texture;
            }
            return texture;
        }

        /// Two drawings swapped a few times a second give the wobbling idle.
        Texture2D Frame(string name, int seed)
        {
            Texture2D a = Art(name + "_a"), b = Art(name + "_b");
            if (a == null || b == null) return a;
            return (int)(Time.time * 3f + seed) % 2 == 0 ? a : b;
        }

        string RandomName() { return Names[Random.Range(0, Names.Length)]; }

        void BuildSlots()
        {
            slots.Clear();
            float width = 9 * KeyPitch + 2 * BlockGap + 2 * RowStagger;
            float left = (CanvasW - width) * 0.5f + KeySize * 0.5f;
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 9; c++)
            {
                slots.Add(new Slot
                {
                    row = r, col = c,
                    letter = RowLetters[r][c].ToString(),
                    key = RowKeys[r][c],
                    type = (SoldierType)(c / 3),
                    keyPos = new Vector2(left + c * KeyPitch + (c / 3) * BlockGap + r * RowStagger,
                                         KeyboardTop + r * KeyPitch + KeySize * 0.5f),
                });
            }
        }

        void NewRun()
        {
            foreach (var s in slots) { s.occupied = false; s.deployed = false; s.cracked = false; s.soldierPos = s.keyPos; }
            effects.Clear();
            // Starting army: 2 swords, 2 spears, 1 archer.
            foreach (var letter in new[] { "Q", "W", "R", "T", "U" })
            {
                var start = slots.Find(s => s.letter == letter);
                start.occupied = true;
                start.name = RandomName();
            }
            kingDefeated = false;
            coins = 0;
            slotsBought = 0;
            for (int i = 0; i < 3; i++) upgradeLevel[i] = 0;
            mapScroll = mapManualScroll = 0f;
            maxDeployed = StartingSlots;
            units.Clear();
            GenerateMap();
            phase = Phase.Map;
        }

        void BeginChoosing()
        {
            units.Clear();
            effects.Clear();
            foreach (var s in slots) { s.deployed = false; }
            var enemies = currentEncounter.enemies;
            for (int i = 0; i < enemies.Length; i++)
            {
                var stats = EnemyStats[enemies[i]];
                stats.health *= currentEncounter.scale;
                stats.damage *= currentEncounter.scale;
                float interval = enemies[i] == EnemyKind.Troll ? TrollInterval
                               : enemies[i] == EnemyKind.Crossbowman ? CrossbowInterval : AttackInterval;
                if (enemies[i] == EnemyKind.King) interval = TrollInterval;
                units.Add(new Unit
                {
                    seed = i,
                    isSoldier = false, enemyKind = enemies[i], stats = stats, health = stats.health,
                    interval = interval, cooldown = interval * 0.5f,
                    // The King is tall, so he starts lower to stay clear of the text at the top.
                    pos = new Vector2(CanvasW * 0.5f + (i - (enemies.Length - 1) * 0.5f) * EnemySpacing,
                                      EnemyY + (enemies[i] == EnemyKind.King ? 70f : 0f)),
                });
            }
            message = "";
            phase = Phase.Choosing;
        }

        // ---------- Update ----------

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            bool confirm = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame;

            switch (phase)
            {
                case Phase.Choosing:
                    foreach (var s in slots)
                    {
                        if (!s.occupied || !kb[s.key].wasPressedThisFrame) continue;
                        s.pressedAt = Time.time;
                        if (s.deployed) s.deployed = false;
                        else if (DeployedCount() < maxDeployed) s.deployed = true;
                    }
                    MoveSoldiersToTargets();
                    if (confirm && DeployedCount() > 0) StartFight();
                    break;

                case Phase.Fighting:
                    // A heavy hit freezes the battle for an instant.
                    if (hitStop > 0f) hitStop -= Time.deltaTime;
                    else Simulate(Time.deltaTime * (kb.tabKey.isPressed ? FastForward : 1f));
                    break;

                case Phase.Won:
                case Phase.Lost:
                    MoveSoldiersToTargets();
                    if (confirm) AfterBattle();
                    break;

                case Phase.Market:
                    MoveSoldiersToTargets();
                    if (kb.digit1Key.wasPressedThisFrame) Recruit(SoldierType.Sword);
                    if (kb.digit2Key.wasPressedThisFrame) Recruit(SoldierType.Spear);
                    if (kb.digit3Key.wasPressedThisFrame) Recruit(SoldierType.Archer);
                    if (kb.digit4Key.wasPressedThisFrame) BuySlot();
                    if (kb.digit5Key.wasPressedThisFrame) Upgrade(SoldierType.Sword);
                    if (kb.digit6Key.wasPressedThisFrame) Upgrade(SoldierType.Spear);
                    if (kb.digit7Key.wasPressedThisFrame) Upgrade(SoldierType.Archer);
                    if (confirm) phase = Phase.Map;
                    break;

                case Phase.Map:
                    UpdateMap(kb);
                    break;

                case Phase.GameOver:
                    if (confirm) NewRun();
                    break;

                case Phase.Ending:
                    UpdateEnding(kb, confirm);
                    break;
            }
        }

        int DeployedCount() { int n = 0; foreach (var s in slots) if (s.occupied && s.deployed) n++; return n; }
        int ArmySize() { int n = 0; foreach (var s in slots) if (s.occupied) n++; return n; }

        /// Swords stand in the front rank, spears behind, archers at the back.
        /// Ranks close up when a type is missing.
        Vector2 FormationPosition(Slot slot)
        {
            int rank = 0;
            for (int t = 0; t < (int)slot.type; t++)
                if (slots.Exists(s => s.occupied && s.deployed && (int)s.type == t)) rank++;
            var sameRank = slots.FindAll(s => s.occupied && s.deployed && s.type == slot.type);
            sameRank.Sort((a, b) => a.keyPos.x.CompareTo(b.keyPos.x));
            int index = sameRank.IndexOf(slot);
            float x = CanvasW * 0.5f + (index - (sameRank.Count - 1) * 0.5f) * FormationSpacing;
            return new Vector2(x, FrontRankY + rank * RankSpacing);
        }

        void MoveSoldiersToTargets()
        {
            foreach (var s in slots)
            {
                if (!s.occupied) { s.soldierPos = s.keyPos; continue; }
                Vector2 target = s.deployed ? FormationPosition(s) : s.keyPos;
                s.soldierPos = Vector2.MoveTowards(s.soldierPos, target, 1400f * Time.deltaTime);
            }
        }

        void StartFight()
        {
            foreach (var s in slots)
            {
                if (!s.occupied || !s.deployed) continue;
                var stats = SoldierStats[s.type];
                float boost = 1f + UpgradeStep * upgradeLevel[(int)s.type];
                stats.health *= boost;
                stats.damage *= boost;
                s.soldierPos = FormationPosition(s);
                float interval = s.type == SoldierType.Archer ? ArcherInterval : AttackInterval;
                effects.Add(new Effect { kind = EffectKind.Dust, pos = s.soldierPos + new Vector2(0, 14), life = 0.5f, color = Ink });
                units.Add(new Unit
                {
                    seed = s.col + s.row,
                    isSoldier = true, soldierType = s.type, slot = s, stats = stats,
                    interval = interval, cooldown = interval * 0.5f,
                    health = stats.health, pos = s.soldierPos,
                });
            }
            phase = Phase.Fighting;
        }

        // ---------- Battle simulation ----------

        void Simulate(float dt)
        {
            dt *= BattlePace;
            foreach (var u in units)
            {
                if (!u.alive) continue;
                u.cooldown -= dt;
                u.flash -= dt;
                u.hurt -= dt;
                var target = PickTarget(u);
                if (target == null) continue;

                Vector2 toTarget = target.pos - u.pos;
                float gap = toTarget.magnitude - u.Radius - target.Radius;
                if (gap <= u.stats.reach)
                {
                    if (u.cooldown <= 0f)
                    {
                        u.cooldown = u.interval;
                        u.flash = HitFlash;
                        u.flashTarget = target.pos;
                        float damage = DamageDealt(u, target);
                        target.health -= damage;
                        if (target.health <= 0f) target.alive = false;
                        ShowHit(u, target, damage);
                    }
                }
                else if (u.stats.speed > 0f)
                {
                    u.pos += toTarget.normalized * Mathf.Min(u.stats.speed * dt, gap - u.stats.reach + 1f);
                }
            }

            // Keep units of the same side from standing on top of each other.
            for (int i = 0; i < units.Count; i++)
            for (int j = i + 1; j < units.Count; j++)
            {
                var a = units[i]; var b = units[j];
                if (!a.alive || !b.alive || a.isSoldier != b.isSoldier) continue;
                Vector2 d = b.pos - a.pos;
                float min = a.Radius + b.Radius + 4f;
                if (d.sqrMagnitude >= min * min) continue;
                if (d.sqrMagnitude < 0.01f) d = new Vector2(1f, 0f);
                Vector2 push = d.normalized * (min - d.magnitude) * 0.5f;
                if (a.stats.speed > 0f) a.pos -= push;
                if (b.stats.speed > 0f) b.pos += push;
            }

            foreach (var u in units)
                if (u.isSoldier) u.slot.soldierPos = u.pos;

            bool enemiesAlive = units.Exists(u => !u.isSoldier && u.alive);
            bool soldiersAlive = units.Exists(u => u.isSoldier && u.alive);
            if (!enemiesAlive) EndFight(true);
            else if (!soldiersAlive) EndFight(false);
        }

        static float DamageDealt(Unit attacker, Unit target)
        {
            float damage = attacker.stats.damage;
            if (attacker.isSoldier)
            {
                if (attacker.soldierType == SoldierType.Archer && target.enemyKind == EnemyKind.Knight) damage *= KnightArrowResist;
                if (attacker.soldierType == SoldierType.Spear && target.enemyKind == EnemyKind.Rider) damage *= SpearVsRider;
            }
            else if (attacker.stats.reach > RangedReach && target.soldierType == SoldierType.Sword)
            {
                damage *= ShieldBlock;
            }
            return damage;
        }

        Unit PickTarget(Unit u)
        {
            // A rider goes for the back rank unless a spear is on the field.
            bool riderJump = !u.isSoldier && u.enemyKind == EnemyKind.Rider &&
                             !units.Exists(x => x.isSoldier && x.alive && x.soldierType == SoldierType.Spear);
            Unit best = null;
            float bestScore = float.MaxValue;
            foreach (var other in units)
            {
                if (!other.alive || other.isSoldier == u.isSoldier) continue;
                float score = riderJump ? -other.pos.y : (other.pos - u.pos).sqrMagnitude;
                if (score < bestScore) { bestScore = score; best = other; }
            }
            return best;
        }

        void EndFight(bool won)
        {
            int lost = 0;
            var fallen = new List<string>();
            lastWon = won;
            foreach (var u in units)
            {
                if (!u.isSoldier) continue;
                if (!u.alive) { u.slot.occupied = false; u.slot.cracked = true; lost++; fallen.Add(u.slot.name); }
                u.slot.deployed = false;
            }
            units.RemoveAll(u => u.isSoldier);

            if (won)
            {
                int reward = currentEncounter.reward;
                coins += reward;
                message = "Victory.  +" + reward + " coins";
                fallenLine = lost == 0 ? "No one fell." : "Fallen: " + string.Join(", ", fallen);
                phase = Phase.Won;
            }
            else
            {
                units.Clear();
                message = "Defeat. No reward.";
                fallenLine = "Fallen: " + string.Join(", ", fallen);
                phase = Phase.Lost;
            }
        }

        void AfterBattle()
        {
            units.Clear();
            if (ArmySize() == 0) { phase = Phase.GameOver; return; }
            if (currentNode != null && currentNode.kind == StopKind.Cathedral && lastWon) { StartEnding(); return; }
            phase = Phase.Map;
        }

        // ---------- Market ----------

        void Recruit(SoldierType type)
        {
            if (coins < RecruitCost) return;
            var free = slots.Find(s => !s.occupied && s.type == type);
            if (free == null) return;
            coins -= RecruitCost;
            free.occupied = true;
            free.name = RandomName();
            free.cracked = false;
            free.soldierPos = free.keyPos;
        }

        int NextSlotCost() { return slotsBought < SlotCosts.Length ? SlotCosts[slotsBought] : -1; }

        void BuySlot()
        {
            int cost = NextSlotCost();
            if (cost < 0 || maxDeployed >= MaxSlots || coins < cost) return;
            coins -= cost;
            slotsBought++;
            maxDeployed++;
        }

        int UpgradeCost(SoldierType type)
        {
            int level = upgradeLevel[(int)type];
            return level < UpgradeCosts.Length ? UpgradeCosts[level] : -1;
        }

        void Upgrade(SoldierType type)
        {
            int cost = UpgradeCost(type);
            if (cost < 0 || coins < cost) return;
            coins -= cost;
            upgradeLevel[(int)type]++;
        }

        string UpgradeLine(int key, string name, SoldierType type)
        {
            int cost = UpgradeCost(type);
            string level = "  (level " + upgradeLevel[(int)type] + ")";
            return cost < 0
                ? key + "   Stronger " + name + ": sold out" + level
                : key + "   Stronger " + name + ", +20% health and damage: " + cost + " coins" + level;
        }

        // ---------- Map ----------

        enum StopKind { Skirmish, Castle, Market, Cathedral }

        class MapNode
        {
            public int row;
            public StopKind kind;
            public Vector2 pos;
            public Encounter encounter;
            public bool visited;
            public readonly List<MapNode> next = new List<MapNode>();
        }

        readonly List<List<MapNode>> mapRows = new List<List<MapNode>>();
        MapNode currentNode;
        Encounter currentEncounter;

        /// Rows of stops from the bottom of the screen to the Cathedral at the top.
        /// Each stop leads to one or two stops in the next row.
        void GenerateMap()
        {
            var rng = new System.Random();
            mapRows.Clear();
            currentNode = null;
            for (int r = 0; r < MapRows; r++)
            {
                int count = r == 0 ? 3 : rng.Next(3, 5);
                var row = new List<MapNode>();
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)(count - 1);
                    row.Add(new MapNode
                    {
                        row = r,
                        kind = PickKind(rng, r),
                        pos = new Vector2(Mathf.Lerp(380, 1220, t) + rng.Next(-35, 36), 760 - r * 108 + rng.Next(-14, 15)),
                    });
                }
                // At most one castle per row, and one market (two in the last row), so rows stay mixed.
                LimitKind(row, StopKind.Castle, 1);
                if (r % MarketEvery != MarketEvery - 1) LimitKind(row, StopKind.Market, 1);
                // The last row always offers a market before the Cathedral.
                if (r == MapRows - 1 && !row.Exists(n => n.kind == StopKind.Market))
                    row[rng.Next(count)].kind = StopKind.Market;
                foreach (var node in row)
                {
                    if (node.kind == StopKind.Skirmish)
                        node.encounter = MakeSkirmish(r, rng.Next(SkirmishByRow[Tier(r)].Length));
                    else if (node.kind == StopKind.Castle)
                        node.encounter = MakeCastle(r);
                }
                mapRows.Add(row);
            }
            mapRows.Add(new List<MapNode> { new MapNode { row = MapRows, kind = StopKind.Cathedral, pos = new Vector2(CanvasW * 0.5f, 760 - MapRows * 108 - 10) } });
            for (int r = 0; r < MapRows; r++) Connect(mapRows[r], mapRows[r + 1], rng);
        }

        static Encounter MakeSkirmish(int row, int option)
        {
            var e = new Encounter(SkirmishReward(row), SkirmishByRow[Tier(row)][option]);
            e.scale = 1f + RowScaling * row;
            return e;
        }

        /// Castles in the last two fifths of the map are guarded by crossbowmen.
        static Encounter MakeCastle(int row)
        {
            var e = row >= MapRows * 3 / 5
                ? new Encounter(CastleReward(row), EnemyKind.Crossbowman, EnemyKind.Castle, EnemyKind.Crossbowman)
                : new Encounter(CastleReward(row), EnemyKind.Castle);
            e.scale = 1f + RowScaling * row;
            return e;
        }

        /// The last battle: the King and two of his knights.
        static Encounter MakeKing()
        {
            var e = new Encounter(0, EnemyKind.Knight, EnemyKind.King, EnemyKind.Knight);
            e.scale = 1f + RowScaling * MapRows * KingScale;
            return e;
        }

#if UNITY_EDITOR
        /// Balance testing helper: fights one encounter with a given team and reports the result.
        /// option -1 means the castle for that row.
        public void DebugSetEnemy(string kind, float health, float damage, float speed)
        {
            var key = (EnemyKind)System.Enum.Parse(typeof(EnemyKind), kind);
            var stats = EnemyStats[key];
            stats.health = health; stats.damage = damage; stats.speed = speed;
            EnemyStats[key] = stats;
        }

        public void DebugSetRule(string field, float value)
        {
            typeof(KeyboardArmyPrototype).GetField(field, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).SetValue(null, value);
        }

        public string DebugFight(int row, int option, int swords, int spears, int archers, int level)
        {
            foreach (var s in slots) { s.occupied = false; s.deployed = false; }
            int[] want = { swords, spears, archers };
            foreach (var s in slots)
                if (want[(int)s.type] > 0) { want[(int)s.type]--; s.occupied = true; }
            for (int i = 0; i < 3; i++) upgradeLevel[i] = level;
            currentEncounter = option == -2 ? MakeKing() : option < 0 ? MakeCastle(row) : MakeSkirmish(row, option);
            BeginChoosing();
            foreach (var s in slots) s.deployed = s.occupied;
            StartFight();
            int steps = 0;
            while (phase == Phase.Fighting && steps < 30000) { Simulate(0.02f); steps++; }
            int lost = swords + spears + archers - ArmySize();
            return (phase == Phase.Won ? "W" : "L") + lost + "/" + (steps * 0.02f).ToString("F0") + "s";
        }
#endif

        static void LimitKind(List<MapNode> row, StopKind kind, int max)
        {
            int seen = 0;
            foreach (var node in row)
                if (node.kind == kind && ++seen > max) node.kind = StopKind.Skirmish;
        }

        static StopKind PickKind(System.Random rng, int row)
        {
            if (row == 0) return StopKind.Skirmish;
            if (row % MarketEvery == MarketEvery - 1) return StopKind.Market;
            double roll = rng.NextDouble();
            if (row == MapRows - 1) return roll < 0.5 ? StopKind.Market : StopKind.Skirmish;
            if (roll < 0.1) return StopKind.Market;
            if (row >= 3 && roll < 0.32) return StopKind.Castle;
            return StopKind.Skirmish;
        }

        static void Connect(List<MapNode> from, List<MapNode> to, System.Random rng)
        {
            for (int i = 0; i < from.Count; i++)
            {
                float t = from.Count == 1 ? 0.5f : i / (float)(from.Count - 1);
                int j = Mathf.RoundToInt(t * (to.Count - 1));
                Link(from[i], to[j]);
                if (to.Count > 1 && rng.NextDouble() < 0.55)
                {
                    int k = j + (rng.Next(2) == 0 ? -1 : 1);
                    if (k < 0) k = j + 1;
                    if (k >= to.Count) k = j - 1;
                    Link(from[i], to[k]);
                }
            }
            // Every stop must be reachable from the row below.
            foreach (var target in to)
            {
                if (from.Exists(n => n.next.Contains(target))) continue;
                MapNode nearest = from[0];
                foreach (var n in from)
                    if (Mathf.Abs(n.pos.x - target.pos.x) < Mathf.Abs(nearest.pos.x - target.pos.x)) nearest = n;
                Link(nearest, target);
            }
            foreach (var n in from) n.next.Sort((a, b) => a.pos.x.CompareTo(b.pos.x));
        }

        static void Link(MapNode a, MapNode b) { if (!a.next.Contains(b)) a.next.Add(b); }

        List<MapNode> Reachable()
        {
            if (currentNode == null) return mapRows[0];
            // A lost battle against the King can be fought again with whoever is left.
            if (currentNode.kind == StopKind.Cathedral) return new List<MapNode> { currentNode };
            return currentNode.next;
        }

        static readonly Key[] DigitKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };

        void UpdateMap(Keyboard kb)
        {
            var options = Reachable();
            MapNode chosen = null;
            for (int i = 0; i < options.Count && i < DigitKeys.Length; i++)
                if (kb[DigitKeys[i]].wasPressedThisFrame) chosen = options[i];

            // The map follows the player's row. The wheel or the arrow keys look ahead.
            var mouse = Mouse.current;
            if (kb.upArrowKey.isPressed) mapManualScroll += 500f * Time.deltaTime;
            if (kb.downArrowKey.isPressed) mapManualScroll -= 500f * Time.deltaTime;
            if (mouse != null) mapManualScroll += Mathf.Clamp(mouse.scroll.ReadValue().y, -1f, 1f) * 60f;
            float follow = currentNode == null ? 0f : currentNode.row * 108f;
            float maxScroll = 95f - (760f - MapRows * 108f - 10f);
            mapManualScroll = Mathf.Clamp(mapManualScroll, -follow, maxScroll - follow);
            mapScroll = Mathf.Lerp(mapScroll, Mathf.Clamp(follow + mapManualScroll, 0f, maxScroll), 10f * Time.deltaTime);

            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 p = ScreenToCanvas(mouse.position.ReadValue());
                p.y -= mapScroll;
                foreach (var o in options)
                    if ((o.pos - p).sqrMagnitude < 42f * 42f) chosen = o;
            }
            if (chosen != null) EnterNode(chosen);
        }

        void EnterNode(MapNode node)
        {
            node.visited = true;
            currentNode = node;
            mapManualScroll = 0f;
            switch (node.kind)
            {
                case StopKind.Skirmish:
                case StopKind.Castle:
                    currentEncounter = node.encounter;
                    BeginChoosing();
                    break;
                case StopKind.Market:
                    phase = Phase.Market;
                    break;
                case StopKind.Cathedral:
                    currentEncounter = MakeKing();
                    BeginChoosing();
                    break;
            }
        }

        string StopName()
        {
            if (currentNode == null) return "";
            if (currentNode.kind == StopKind.Cathedral) return "The Black Cathedral";
            return currentNode.kind + "  (step " + (currentNode.row + 1) + " of " + MapRows + ")";
        }

        static string Describe(MapNode node)
        {
            if (node.kind == StopKind.Market) return "Market";
            if (node.kind == StopKind.Cathedral) return "The King";
            var counts = new Dictionary<EnemyKind, int>();
            foreach (var e in node.encounter.enemies) { counts.TryGetValue(e, out int c); counts[e] = c + 1; }
            var parts = new List<string>();
            foreach (var pair in counts) parts.Add(pair.Value + " " + EnemyStats[pair.Key].label);
            return string.Join(", ", parts) + "\n+" + node.encounter.reward + " coins";
        }

        Vector2 ScreenToCanvas(Vector2 screen)
        {
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
            return new Vector2(world.x, -world.y);
        }

        static readonly Color Accent = new Color(0.55f, 0.12f, 0.12f);
        static readonly Color DimInk = new Color(0.10f, 0.09f, 0.08f, 0.45f);

        void DrawMap()
        {
            int swords = slots.FindAll(s => s.occupied && s.type == SoldierType.Sword).Count;
            int spears = slots.FindAll(s => s.occupied && s.type == SoldierType.Spear).Count;
            int archers = slots.FindAll(s => s.occupied && s.type == SoldierType.Archer).Count;
            var options = Reachable();

            // The map layer scrolls; the bars drawn after it do not.
            drawOffset = new Vector2(0f, mapScroll);

            // Paths.
            foreach (var row in mapRows)
            foreach (var node in row)
            foreach (var target in node.next)
            {
                bool walked = node.visited && target.visited;
                bool open = node == currentNode;
                DashedLine(node.pos, target.pos, walked ? Accent : open ? Ink : DimInk, walked || open ? 3f : 2f);
            }

            // Stops.
            foreach (var row in mapRows)
            foreach (var node in row)
            {
                int option = options.IndexOf(node);
                Color c = node.visited ? Accent : option >= 0 ? Ink : DimInk;
                DrawStopIcon(node, c);
                if (node == currentNode)
                {
                    var banner = Art("icon_banner");
                    if (banner != null) DrawTexture(new Rect(node.pos.x - 62, node.pos.y - 34, 38, 50), banner, Color.white, false);
                    else Text(new Rect(node.pos.x + 24, node.pos.y - 10, 110, 20), "you are here", 13, Accent);
                }
                if (option < 0) continue;
                Outline(new Rect(node.pos.x - 34, node.pos.y - 34, 68, 68), Ink, 2f);
                Text(new Rect(node.pos.x - 34, node.pos.y - 58, 68, 22), (option + 1).ToString(), 18, Ink);
                Text(new Rect(node.pos.x + 38, node.pos.y - 20, 150, 40), Describe(node), 13, Ink);
            }

            drawOffset = Vector2.zero;
            Fill(new Rect(-400, 0, CanvasW + 800, 46), Parchment);
            Fill(new Rect(-400, 836, CanvasW + 800, 64), Parchment);
            Text(new Rect(0, 8, 520, 30), "Coins " + coins + "      Slots " + maxDeployed, 20, Ink);
            Text(new Rect(1080, 8, 520, 30), "Army: " + swords + " sword, " + spears + " spear, " + archers + " archer", 20, Ink);
            Text(new Rect(0, 842, CanvasW, 26), "Click a framed stop, or press its number, to march there.   Scroll or use the arrow keys to look ahead.", 18, Ink);
            Text(new Rect(0, 868, CanvasW, 24), currentNode == null
                ? "The old King sits in the Black Cathedral. March there and take his crown."
                : "Step " + (currentNode.row + 1) + " of " + MapRows + " on the road to the Black Cathedral.", 15, Ink);
        }

        void DrawStopIcon(MapNode node, Color c)
        {
            Vector2 p = node.pos;
            string iconName = node.kind == StopKind.Skirmish ? "icon_swords" : node.kind == StopKind.Castle ? "icon_tower"
                            : node.kind == StopKind.Market ? "icon_purse" : "icon_cathedral";
            var icon = Art(iconName);
            if (icon != null)
            {
                float h = node.kind == StopKind.Cathedral ? 110f : 46f, w = h * icon.width / icon.height;
                DrawTexture(new Rect(p.x - w * 0.5f, p.y - h * 0.5f, w, h), icon, c, false);
                return;
            }
            switch (node.kind)
            {
                case StopKind.Skirmish:
                    DrawLine(p + new Vector2(-15, -15), p + new Vector2(15, 15), c, 4f);
                    DrawLine(p + new Vector2(-15, 15), p + new Vector2(15, -15), c, 4f);
                    break;
                case StopKind.Castle:
                    Fill(new Rect(p.x - 16, p.y - 6, 32, 22), c);
                    Fill(new Rect(p.x - 16, p.y - 16, 8, 10), c);
                    Fill(new Rect(p.x - 4, p.y - 16, 8, 10), c);
                    Fill(new Rect(p.x + 8, p.y - 16, 8, 10), c);
                    break;
                case StopKind.Market:
                    Outline(new Rect(p.x - 15, p.y - 15, 30, 30), c, 3f);
                    Text(new Rect(p.x - 15, p.y - 15, 30, 30), "$", 20, c);
                    break;
                case StopKind.Cathedral:
                    Fill(new Rect(p.x - 26, p.y - 4, 52, 24), c);
                    Fill(new Rect(p.x - 26, p.y - 22, 10, 18), c);
                    Fill(new Rect(p.x - 5, p.y - 30, 10, 26), c);
                    Fill(new Rect(p.x + 16, p.y - 22, 10, 18), c);
                    break;
            }
        }

        void DashedLine(Vector2 a, Vector2 b, Color c, float thickness)
        {
            Vector2 d = b - a;
            float length = d.magnitude;
            Vector2 dir = d / length;
            // Leave room around the stop icons.
            for (float t = 40f; t < length - 40f; t += 18f)
                DrawLine(a + dir * t, a + dir * Mathf.Min(t + 10f, length - 40f), c, thickness);
        }

        // ---------- Effects ----------

        enum EffectKind { Number, Projectile, Slash, Splat, Dust }

        class Effect
        {
            public EffectKind kind;
            public Vector2 pos, to;
            public float age, life;
            public string text;
            public Color color;
            public int seed;
        }

        readonly List<Effect> effects = new List<Effect>();
        float shake, hitStop;

        /// Called for every attack that lands. Purely visual: the damage is already applied.
        void ShowHit(Unit attacker, Unit target, float damage)
        {
            bool ranged = attacker.stats.reach > RangedReach;
            Color side = attacker.isSoldier ? Ink : Accent;
            target.hurt = HitFlash;
            target.hurtDir = (target.pos - attacker.pos).normalized;

            if (ranged)
                effects.Add(new Effect { kind = EffectKind.Projectile, pos = attacker.pos, to = target.pos, life = 0.2f, color = side, seed = attacker.isSoldier ? 0 : 1 });
            else
                effects.Add(new Effect { kind = EffectKind.Slash, pos = target.pos, life = 0.22f, color = side, seed = Random.Range(0, 1000) });

            effects.Add(new Effect
            {
                kind = EffectKind.Number, pos = target.pos + new Vector2(Random.Range(-10f, 10f), -target.Radius - 6f),
                life = 0.7f, text = Mathf.RoundToInt(damage).ToString(), color = target.isSoldier ? Accent : Ink,
            });

            if (damage >= 30f) shake = Mathf.Max(shake, 4f);
            if (!target.alive)
            {
                // The dead leave an ink blot that stays until the battle is over.
                effects.Add(new Effect { kind = EffectKind.Splat, pos = target.pos, life = float.MaxValue, color = Ink, seed = Random.Range(0, 1000) });
                shake = Mathf.Max(shake, target.Radius > 30f ? 14f : 8f);
                hitStop = 0.05f;
            }
        }

        void UpdateEffects(float dt)
        {
            shake = Mathf.MoveTowards(shake, 0f, 40f * dt);
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                effects[i].age += dt;
                if (effects[i].age >= effects[i].life) effects.RemoveAt(i);
            }
        }

        void DrawEffects(bool underUnits)
        {
            foreach (var e in effects)
            {
                if ((e.kind == EffectKind.Splat) != underUnits) continue;
                float t = e.life > 1000f ? 0f : e.age / e.life;
                switch (e.kind)
                {
                    case EffectKind.Splat:
                        float grow = Mathf.Clamp01(e.age / 0.12f);
                        var blot = Art(e.seed % 2 == 0 ? "fx_splat1" : "fx_splat2");
                        if (blot != null)
                        {
                            float size = 96f * grow;
                            DrawTexture(new Rect(e.pos.x - size * 0.5f, e.pos.y - size * 0.4f, size, size * blot.height / blot.width),
                                blot, new Color(1, 1, 1, 0.9f), e.seed % 3 == 0);
                            break;
                        }
                        var rng = new System.Random(e.seed);
                        for (int k = 0; k < 7; k++)
                        {
                            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                            float dist = k == 0 ? 0f : 8f + (float)rng.NextDouble() * 26f;
                            float size = (k == 0 ? 34f : 6f + (float)rng.NextDouble() * 14f) * grow;
                            Vector2 c = e.pos + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist * grow;
                            Disc(c, size, new Color(Ink.r, Ink.g, Ink.b, 0.85f));
                        }
                        break;
                    case EffectKind.Dust:
                        var dust = Art("fx_dust");
                        if (dust != null)
                        {
                            float size = 40f + 30f * t;
                            DrawTexture(new Rect(e.pos.x - size * 0.5f, e.pos.y - size * 0.3f, size, size * dust.height / dust.width),
                                dust, new Color(1, 1, 1, 0.7f * (1f - t)), false);
                        }
                        break;
                    case EffectKind.Projectile:
                        Vector2 dir = (e.to - e.pos).normalized;
                        Vector2 head = Vector2.Lerp(e.pos, e.to, t);
                        // The arrow is drawn pointing up and the bolt pointing down, so each is turned to face its target.
                        var shot = Art(e.seed == 0 ? "fx_arrow" : "fx_bolt");
                        if (shot != null)
                        {
                            float degrees = Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg + (e.seed == 0 ? -90f : 90f);
                            float h = 44f, w = h * shot.width / shot.height;
                            DrawTexture(new Rect(head.x - w * 0.5f, head.y - h * 0.5f, w, h), shot, Color.white, false, degrees);
                        }
                        else DrawLine(head - dir * 22f, head, e.color, 3f);
                        break;
                    case EffectKind.Slash:
                        float fade = 1f - t;
                        if (slashTexture != null)
                        {
                            float size = 64f + 16f * t;
                            DrawTexture(new Rect(e.pos.x - size * 0.5f, e.pos.y - size * 0.5f, size, size * slashTexture.height / slashTexture.width),
                                slashTexture, new Color(e.color.r, e.color.g, e.color.b, fade), e.seed % 2 == 0);
                        }
                        else DrawLine(e.pos + new Vector2(-18, 14), e.pos + new Vector2(18, -14), new Color(e.color.r, e.color.g, e.color.b, fade), 4f);
                        break;
                    case EffectKind.Number:
                        Text(new Rect(e.pos.x - 50, e.pos.y - 14 - 34f * t, 100, 28), e.text, 20,
                            new Color(e.color.r, e.color.g, e.color.b, 1f - t * t));
                        break;
                }
            }
        }

        // ---------- Drawing ----------
        // Every frame the screen is rebuilt in draw order from pooled sprites and labels.
        // Positions use a 1600x900 canvas with y pointing down; DrawCall converts to world space.

        [Tooltip("Font for headings. Leave empty to use the default TextMesh Pro font.")]
        public TMP_FontAsset headingFont;

        Camera cam;
        Transform drawRoot;
        readonly List<SpriteRenderer> spritePool = new List<SpriteRenderer>();
        readonly List<TextMeshPro> textPool = new List<TextMeshPro>();
        readonly Dictionary<Texture2D, Sprite> textureSprites = new Dictionary<Texture2D, Sprite>();
        Sprite squareSprite, discSprite;
        TMP_FontAsset bodyFont;
        int spritesUsed, textsUsed, drawOrder;
        Vector2 drawOffset;

        void SetUpDrawing()
        {
            cam = Camera.main;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Parchment;
            drawRoot = new GameObject("Drawing").transform;
            // Small text such as key letters must stay easy to read, so it uses a plain font.
            bodyFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (bodyFont == null) bodyFont = TMP_Settings.defaultFontAsset;

            var white = new Texture2D(4, 4);
            var pixels = new Color[16];
            for (int i = 0; i < 16; i++) pixels[i] = Color.white;
            white.SetPixels(pixels); white.Apply();
            squareSprite = Sprite.Create(white, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

            const int n = 64;
            var disc = new Texture2D(n, n);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                disc.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(n * 0.5f - 1f - d)));
            }
            disc.Apply();
            discSprite = Sprite.Create(disc, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        void LateUpdate()
        {
            if (cam == null || slots.Count == 0) return;
            UpdateEffects(Time.deltaTime);

            // Show the whole canvas whatever the window shape, and shake on heavy hits.
            cam.orthographicSize = Mathf.Max(CanvasH * 0.5f, CanvasW * 0.5f / cam.aspect);
            Vector2 jolt = Random.insideUnitCircle * shake;
            cam.transform.position = new Vector3(CanvasW * 0.5f + jolt.x, -CanvasH * 0.5f + jolt.y, -10f);

            spritesUsed = textsUsed = drawOrder = 0;
            drawOffset = Vector2.zero;
            Render();
            for (int i = spritesUsed; i < spritePool.Count; i++) spritePool[i].enabled = false;
            for (int i = textsUsed; i < textPool.Count; i++) textPool[i].enabled = false;
        }

        void Render()
        {
            // The background is drawn a little larger than the canvas so screen shake never shows its edge.
            var background = Art(phase == Phase.Map ? "bg_parchment" : "bg_battle");
            if (background != null)
            {
                DrawTexture(new Rect(-40, -22, CanvasW + 80, CanvasH + 44), background, Color.white, false);
                // A thin veil keeps the background drawing from competing with the units.
                Fill(new Rect(-40, -22, CanvasW + 80, CanvasH + 44), new Color(Parchment.r, Parchment.g, Parchment.b, 0.3f));
            }

            if (phase == Phase.Map) { DrawMap(); return; }

            if (phase != Phase.Ending) DrawHud();
            DrawKeyboard();
            if (phase == Phase.Choosing) DrawFormationGuide();
            DrawEffects(true);
            foreach (var u in units) if (!u.isSoldier && u.alive) DrawEnemy(u);
            DrawSoldiers();
            DrawEffects(false);
            DrawOverlay();
        }

        void DrawHud()
        {
            Text(new Rect(0, 4, CanvasW, 36),
                StopName() + "      Coins " + coins +
                "      Army " + ArmySize() + "      On the field " + DeployedCount() + " / " + maxDeployed, 24, Ink);

            string hint = "";
            if (phase == Phase.Choosing)
                hint = DeployedCount() > 0
                    ? "Press a soldier's key to send or recall them.   SPACE to start the battle."
                    : "Press a soldier's key to send them into battle.";
            else if (phase == Phase.Fighting) hint = "The battle plays itself.   Hold TAB to fast-forward.";
            Text(new Rect(0, 38, CanvasW, 28), hint, 18, Ink);
        }

        void DrawKeyboard()
        {
            foreach (var s in slots)
            {
                // A key dips for a moment when it is pressed.
                float dip = Mathf.Clamp01(1f - (Time.time - s.pressedAt) / 0.12f) * 5f;
                var r = new Rect(s.keyPos.x - KeySize * 0.5f + dip, s.keyPos.y - KeySize * 0.5f + dip, KeySize - dip * 2f, KeySize - dip * 2f);
                Outline(r, s.occupied ? Ink : FaintInk, 2f);
                Text(new Rect(r.x + 4, r.y + 2, 20, 20), s.letter, 14, s.occupied ? Ink : FaintInk);
                if (s.occupied && s.deployed && phase == Phase.Choosing)
                    Fill(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), new Color(0, 0, 0, 0.12f));
                if (s.cracked)
                {
                    // A key that lost its soldier stays cracked until a recruit fills it.
                    Color crack = new Color(Accent.r, Accent.g, Accent.b, 0.7f);
                    Vector2 a = new Vector2(r.x + 14, r.y + 6), b = new Vector2(r.center.x - 4, r.center.y - 2);
                    Vector2 c = new Vector2(r.center.x + 8, r.center.y + 4), d = new Vector2(r.xMax - 16, r.yMax - 6);
                    DrawLine(a, b, crack, 2f); DrawLine(b, c, crack, 2f); DrawLine(c, d, crack, 2f);
                }
            }
            // Block labels under the keyboard.
            string[] names = { "Sword and shield", "Spear", "Archer" };
            for (int b = 0; b < 3; b++)
            {
                var mid = slots.Find(s => s.row == 2 && s.col == b * 3 + 1);
                Text(new Rect(mid.keyPos.x - 120, KeyboardTop + 3 * KeyPitch - 4, 240, 22), names[b], 15, Ink);
            }
        }

        void DrawFormationGuide()
        {
            Outline(new Rect(CanvasW * 0.5f - 330, FrontRankY - 40, 660, RankSpacing * 3 + 20), FaintInk, 2f);
            Text(new Rect(CanvasW * 0.5f - 330, FrontRankY - 66, 660, 22), "Battle area", 15, FaintInk);
        }

        /// Where a unit is drawn: its position plus a hop when it strikes and a jolt when it is hit.
        static Vector2 Jolted(Unit u, Vector2 pos)
        {
            if (u == null) return pos;
            if (u.flash > 0f && u.stats.reach <= RangedReach)
                pos += (u.flashTarget - u.pos).normalized * Mathf.Sin(u.flash / HitFlash * Mathf.PI) * 12f;
            if (u.hurt > 0f) pos += u.hurtDir * Mathf.Sin(u.hurt / HitFlash * Mathf.PI) * 7f;
            return pos;
        }

        void DrawSoldiers()
        {
            foreach (var s in slots)
            {
                if (!s.occupied) continue;
                Unit unit = units.Find(u => u.isSoldier && u.slot == s);
                if (unit != null && !unit.alive) continue;
                var stats = SoldierStats[s.type];
                Vector2 pos = Jolted(unit, s.soldierPos);
                bool hurt = unit != null && unit.hurt > 0f;
                // Soldiers bob while they walk between their key and the field.
                Vector2 goal = s.deployed && phase == Phase.Choosing ? FormationPosition(s) : s.keyPos;
                if (unit == null && (s.soldierPos - goal).sqrMagnitude > 4f) pos.y -= Mathf.Abs(Mathf.Sin(Time.time * 22f)) * 6f;

                var r = new Rect(pos.x - 20, pos.y - 20, 40, 40);
                float labelY = r.y - 20;
                var frame = Frame(SoldierArt[(int)s.type], s.col + s.row);
                if (frame != null)
                {
                    float h = SoldierHeight[(int)s.type], w = h * frame.width / frame.height;
                    // Ink cannot be tinted, so a soldier who is hit flickers instead.
                    DrawTexture(new Rect(pos.x - w * 0.5f, pos.y + 22 - h, w, h), frame, new Color(1, 1, 1, hurt ? 0.45f : 1f), false);
                    labelY = pos.y + 22 - h - 16;
                }
                else
                {
                    Fill(r, hurt ? Color.Lerp(stats.color, Color.white, 0.6f) : stats.color);
                    Text(r, stats.label, 16, Parchment);
                }
                if ((s.soldierPos - s.keyPos).sqrMagnitude > 400f)
                    Text(new Rect(r.x, labelY, 40, 18), s.letter, 14, Ink);
                if (unit != null) HealthBar(unit);
            }
        }

        void DrawEnemy(Unit u)
        {
            Vector2 pos = Jolted(u, u.pos);
            var frame = Frame(EnemyArt[u.enemyKind], u.seed);
            float top;
            if (frame != null)
            {
                float h = EnemyHeight[u.enemyKind], w = h * frame.width / frame.height;
                top = pos.y + u.Radius - h;
                DrawTexture(new Rect(pos.x - w * 0.5f, top, w, h), frame, new Color(1, 1, 1, u.hurt > 0f ? 0.45f : 1f), false);
            }
            else
            {
                float w = u.stats.size, h = u.enemyKind == EnemyKind.Castle ? u.stats.size * 0.7f : u.stats.size;
                top = pos.y - h * 0.5f;
                Fill(new Rect(pos.x - w * 0.5f, top, w, h), u.hurt > 0f ? Color.Lerp(u.stats.color, Color.white, 0.6f) : u.stats.color);
            }
            // Names are shown while the player is choosing a team, and always for the King.
            if (phase == Phase.Choosing || u.enemyKind == EnemyKind.King)
                Text(new Rect(pos.x - 80, top - 22, 160, 20), u.stats.label, 14, Ink);
            HealthBar(u);
        }

        void HealthBar(Unit u)
        {
            float w = Mathf.Max(40f, u.stats.size);
            var back = new Rect(u.pos.x - w * 0.5f, u.pos.y + u.Radius + 4, w, 6);
            Fill(back, FaintInk);
            Fill(new Rect(back.x, back.y, w * Mathf.Clamp01(u.health / u.stats.health), 6), new Color(0.6f, 0.1f, 0.1f));
        }

        void DrawOverlay()
        {
            switch (phase)
            {
                case Phase.Won:
                case Phase.Lost:
                    Panel(message, fallenLine + "\n\nSPACE to continue");
                    break;
                case Phase.Market:
                    int slotCost = NextSlotCost();
                    string slotLine = slotCost < 0 || maxDeployed >= MaxSlots
                        ? "4   Extra slot: sold out"
                        : "4   Extra slot on the field: " + slotCost + " coins";
                    Panel("Market      Coins " + coins,
                        "1   Recruit sword and shield: " + RecruitCost + " coins\n" +
                        "2   Recruit spearman: " + RecruitCost + " coins\n" +
                        "3   Recruit archer: " + RecruitCost + " coins\n" +
                        slotLine + "\n" +
                        UpgradeLine(5, "swords", SoldierType.Sword) + "\n" +
                        UpgradeLine(6, "spears", SoldierType.Spear) + "\n" +
                        UpgradeLine(7, "archers", SoldierType.Archer) + "\n\nSPACE to march on");
                    break;
                case Phase.GameOver:
                    Panel("Your army is gone.", "SPACE to start again");
                    break;
                case Phase.Ending:
                    DrawEnding();
                    break;
            }
        }

        // ---------- Ending ----------
        // The player wins the crown, and then the army gives the orders.

        int endingStep, obeyed;
        float endingTimer;
        Slot orderedKey;
        bool refused, kingDefeated;
        string fallenLine = "";
        const int OrdersToObey = 6;
        const float RefuseAfter = 8f;

        void StartEnding()
        {
            kingDefeated = true;
            units.Clear();
            effects.Clear();
            endingStep = 0; endingTimer = 0f; obeyed = 0; refused = false; orderedKey = null;
            phase = Phase.Ending;
        }

        void NextOrder()
        {
            var living = slots.FindAll(s => s.occupied && s != orderedKey);
            if (living.Count == 0) living = slots.FindAll(s => s.occupied);
            orderedKey = living[Random.Range(0, living.Count)];
            endingTimer = 0f;
        }

        void UpdateEnding(Keyboard kb, bool confirm)
        {
            endingTimer += Time.deltaTime;
            switch (endingStep)
            {
                case 0:
                case 1:
                    if (confirm || endingTimer > 5f)
                    {
                        endingStep++; endingTimer = 0f;
                        if (endingStep == 2) NextOrder();
                    }
                    break;
                case 2:
                    if (kb[orderedKey.key].wasPressedThisFrame)
                    {
                        orderedKey.pressedAt = Time.time;
                        shake = 5f;
                        obeyed++;
                        if (obeyed >= OrdersToObey) { endingStep = 3; endingTimer = 0f; }
                        else NextOrder();
                    }
                    else if (endingTimer > RefuseAfter) { refused = true; endingStep = 3; endingTimer = 0f; }
                    break;
                case 3:
                    if (confirm && endingTimer > 1f) NewRun();
                    break;
            }
        }

        void DrawEnding()
        {
            if (endingStep == 0) Panel("The King falls.", "His crown rolls across the stones and stops at your feet.\n\nSPACE");
            else if (endingStep == 1) Panel("You put it on.", "Your army turns to face you.\n\nSPACE");
            else if (endingStep == 2)
            {
                var r = new Rect(orderedKey.keyPos.x - KeySize * 0.5f, orderedKey.keyPos.y - KeySize * 0.5f, KeySize, KeySize);
                float pulse = 0.25f + 0.2f * Mathf.Sin(Time.time * 6f);
                Fill(r, new Color(Accent.r, Accent.g, Accent.b, pulse));
                Outline(r, Accent, 4f);
                Text(new Rect(0, 250, CanvasW, 110), "OBEY", 90, Accent);
                Text(new Rect(0, 370, CanvasW, 40), orderedKey.name + " orders you:  press  " + orderedKey.letter, 26, Ink);
            }
            else if (refused) Panel("You take your hands from the keys.", "The crown slips and falls.\nSomeone else will pick it up.\n\nSPACE to begin again");
            else Panel("You obeyed.", "The old King was only the last one who won.\nNow it is you.\n\nSPACE to begin again");
        }

        void Panel(string title, string body)
        {
            var r = new Rect(CanvasW * 0.5f - 420, 170, 840, 400);
            Fill(r, new Color(Parchment.r, Parchment.g, Parchment.b, 0.96f));
            Outline(r, Ink, 3f);
            Text(new Rect(r.x, r.y + 20, r.width, 50), title, 30, Ink);
            Text(new Rect(r.x, r.y + 80, r.width, r.height - 100), body, 20, Ink);
        }

        // ---------- Drawing helpers ----------

        SpriteRenderer NextSprite(Sprite sprite, Vector2 centre, Vector2 size, float degrees, Color c)
        {
            if (spritesUsed == spritePool.Count)
            {
                var go = new GameObject("Sprite");
                go.transform.SetParent(drawRoot, false);
                spritePool.Add(go.AddComponent<SpriteRenderer>());
            }
            var sr = spritePool[spritesUsed++];
            sr.enabled = true;
            sr.sprite = sprite;
            sr.color = c;
            sr.flipX = false;
            sr.sortingOrder = drawOrder++;
            sr.transform.position = new Vector3(centre.x + drawOffset.x, -(centre.y + drawOffset.y), 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, degrees);
            sr.transform.localScale = new Vector3(size.x, size.y, 1f);
            return sr;
        }

        void Fill(Rect r, Color c)
        {
            NextSprite(squareSprite, r.center, r.size, 0f, c);
        }

        void Disc(Vector2 centre, float diameter, Color c)
        {
            NextSprite(discSprite, centre, new Vector2(diameter, diameter), 0f, c);
        }

        void DrawTexture(Rect r, Texture2D texture, Color tint, bool flip, float degrees = 0f)
        {
            if (!textureSprites.TryGetValue(texture, out Sprite sprite))
            {
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 1f);
                textureSprites[texture] = sprite;
            }
            NextSprite(sprite, r.center, new Vector2(r.width / texture.width, r.height / texture.height), degrees, tint).flipX = flip;
        }

        void Outline(Rect r, Color c, float t)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        void Text(Rect r, string text, int size, Color c)
        {
            if (textsUsed == textPool.Count)
            {
                var go = new GameObject("Label");
                go.transform.SetParent(drawRoot, false);
                var created = go.AddComponent<TextMeshPro>();
                created.alignment = TextAlignmentOptions.Center;
                created.textWrappingMode = TextWrappingModes.NoWrap;
                created.overflowMode = TextOverflowModes.Overflow;
                textPool.Add(created);
            }
            var label = textPool[textsUsed++];
            label.enabled = true;
            bool heading = headingFont != null && size >= HeadingSize;
            label.font = heading ? headingFont : bodyFont;
            label.fontStyle = heading ? FontStyles.Normal : FontStyles.Bold;
            label.fontSize = size * 10f * (heading ? 1.15f : 1f);
            label.color = c;
            label.text = text;
            label.rectTransform.sizeDelta = r.size;
            label.transform.position = new Vector3(r.center.x + drawOffset.x, -(r.center.y + drawOffset.y), 0f);
            label.sortingOrder = drawOrder++;
        }

        const int HeadingSize = 22;

        void DrawLine(Vector2 a, Vector2 b, Color c, float thickness)
        {
            Vector2 d = b - a;
            // The canvas y axis points down, so the angle flips in world space.
            float degrees = Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg;
            NextSprite(squareSprite, (a + b) * 0.5f, new Vector2(d.magnitude, thickness), degrees, c);
        }
    }
}
