using System;
using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    /// <summary>
    /// 透视标记（IMGUI 屏幕绘制）。
    /// 生物 = BuildingEntity.animal，颜色按危险度；陷阱 = 危险组件，黄色。
    /// 炮塔额外画枪口射线，音波炮画朝向箭头。
    /// </summary>
    internal static class Esp
    {
        private sealed class Entry
        {
            public BuildingEntity Entity;
            public Vector3 World;
            public Color Color;
            public string Label;
            public bool HasAim;
            public Vector3 AimFrom;
            public Vector3 AimTo;
            public bool AimAtPlayer;
            public bool Danger;
            public int AimStyle; // 1=炮塔（双虚线） 2=音波炮（多箭头）
            public bool HasDrop;   // 钟乳石/冰锥/碎颅者：垂直落线
            public Vector3 DropFrom;
            public Vector3 DropTo;
            public float MineRadius; // 地雷爆炸范围（>0 时画虚线圆）
        }

        private static readonly List<Entry> Entries = new List<Entry>();

        /// <summary>已脱离顶部的下落陷阱：实例 id → 首次发现脱离的时间。</summary>
        private static readonly Dictionary<int, float> DropDetachedAt = new Dictionary<int, float>();
        private static System.Reflection.FieldInfo _droppedField;
        private static float _dropCleanupAt;

        /// <summary>被取消追踪的类别（默认空 = 全追踪）。</summary>
        internal static readonly HashSet<string> Disabled = new HashSet<string>();

        internal static void LoadDisabled(string raw)
        {
            Disabled.Clear();
            if (string.IsNullOrEmpty(raw))
            {
                return;
            }

            string[] parts = raw.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string key = parts[i].Trim();
                if (key.Length > 0)
                {
                    Disabled.Add(key);
                }
            }
        }

        internal static string DisabledString()
        {
            if (Disabled.Count == 0)
            {
                return string.Empty;
            }

            List<string> keys = new List<string>(Disabled);
            keys.Sort(StringComparer.Ordinal);
            return string.Join(",", keys.ToArray());
        }

        internal static readonly string[][] FilterItems =
        {
            new[] { "tick", "洞穴蜱 / 藤蔓蜱" },
            new[] { "thornbackyoung", "棘背兽" },
            new[] { "thornbackelder", "棘背兽长老" },
            new[] { "shadecrawler", "暗影爬行者" },
            new[] { "crystalenemy", "晶体敌人" },
            new[] { "guard", "守卫" },
            new[] { "othercreature", "其他生物" },
            new[] { "turret", "炮塔 / 天花板炮塔" },
            new[] { "mine", "地雷 / 枪用地雷" },
            new[] { "beartrap", "捕兽夹" },
            new[] { "fan", "风扇陷阱" },
            new[] { "spike", "尖刺" },
            new[] { "stalactite", "钟乳石 / 冰锥" },
            new[] { "saw", "锯片" },
            new[] { "drone", "激光无人机" },
            new[] { "cannon", "音波炮" },
            new[] { "coil", "线圈" },
            new[] { "othertrap", "其他陷阱" }
        };

        private sealed class Info
        {
            public byte Kind;
            public string Category;
        }

        // 实体分类缓存：0=忽略 1=生物 2=陷阱。每帧对上百个实体做十几次 GetComponent 太贵。
        private static readonly Dictionary<int, Info> ClassCache = new Dictionary<int, Info>();
        private static int _cacheWorldId;

        private static float _refreshAt;
        private static Texture2D _texture;
        private static Texture2D _debugTexture;
        private static GUIStyle _labelStyle;

        private static Body CurrentPlayer;
        private static Camera _camera;
        private static float _cameraAt;

        private static Camera GetCamera()
        {
            if (_camera != null && Time.unscaledTime < _cameraAt)
            {
                return _camera;
            }

            _cameraAt = Time.unscaledTime + 2f;
            _camera = FindGameCamera();
            return _camera;
        }

        private static readonly Color LowColor = new Color(0.35f, 1f, 0.45f, 0.55f);
        private static readonly Color MidColor = new Color(1f, 0.62f, 0.15f, 0.75f);
        private static readonly Color HighColor = new Color(1f, 0.25f, 0.25f, 0.95f);
        private static readonly Color TrapColor = new Color(1f, 0.92f, 0.25f, 0.8f);
        private static readonly Color AimColor = new Color(1f, 0.15f, 0.15f, 0.9f);
        private static readonly Color AimDangerColor = new Color(1f, 0.05f, 0.02f, 1f);
        private static readonly Color DropLineColor = new Color(1f, 0.62f, 0.15f, 0.95f);
        private static readonly Color DropArrowColor = new Color(1f, 0.92f, 0.2f, 1f);
        private static readonly Color MineColor = new Color(1f, 0.62f, 0.15f, 0.9f);

        /// <summary>地雷默认爆炸半径（ExplosionParams.range 默认值）。</summary>
        private const float MineRange = 12f;

        private const float BoxSize = 46f;

        internal static float Range = 60f;

        internal static void DrawGui(Body player, bool showMonsters, bool showTraps)
        {
            if (player == null || (!showMonsters && !showTraps) || !GameApi.InRun())
            {
                return;
            }

            // 只在重绘事件里画，Layout 等事件直接跳过（这是最大的省法）
            if (Event.current != null && Event.current.type != EventType.Repaint)
            {
                return;
            }

            Camera camera = GetCamera();
            if (camera == null)
            {
                return;
            }

            CurrentPlayer = player;

            if (Time.unscaledTime >= _refreshAt)
            {
                _refreshAt = Time.unscaledTime + 0.6f;
                Refresh(player, showMonsters, showTraps);
            }

            if (Entries.Count == 0)
            {
                return;
            }

            EnsureAssets();

            Vector3 origin = camera.WorldToScreenPoint(player.transform.position);
            if (origin.z <= 0f)
            {
                return;
            }

            Vector2 from = new Vector2(origin.x, Screen.height - origin.y);
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float margin = 46f;
            int edgeCount = 0;

            for (int i = 0; i < Entries.Count; i++)
            {
                Entry entry = Entries[i];
                BuildingEntity entity = entry.Entity;
                if (entity == null)
                {
                    continue;
                }

                Vector3 world = entity.transform.position;
                Vector3 point = camera.WorldToScreenPoint(world);
                Vector2 to = new Vector2(point.x, Screen.height - point.y);

                bool behind = point.z <= 0f;
                bool inside = !behind
                              && to.x >= margin && to.x <= Screen.width - margin
                              && to.y >= margin && to.y <= Screen.height - margin;

                // 瞄准线（炮塔双虚线 / 音波炮箭头）不受目标是否在屏幕内影响，一律按投影画
                if (entry.HasAim)
                {
                    DrawAim(entry, camera);
                }

                if (entry.HasDrop)
                {
                    DrawDropLine(entry, camera);
                }

                if (entry.MineRadius > 0f)
                {
                    DrawDashedCircle(entry.World, entry.MineRadius, MineColor, camera);
                }

                if (inside)
                {
                    DrawLine(from, to, entry.Color);
                    DrawBox(to, BoxSize, entry.Color);

                    if (!string.IsNullOrEmpty(entry.Label))
                    {
                        DrawLabel(to, entry.Label, entry.Color, 0f);
                    }

                    continue;
                }

                // 视野外：在屏幕边缘画一个指向它的箭头
                if (edgeCount >= 14)
                {
                    continue;
                }

                edgeCount++;

                Vector2 direction = to - center;
                if (behind)
                {
                    direction = -direction;
                }

                if (direction.sqrMagnitude < 1f)
                {
                    direction = Vector2.down;
                }

                Vector2 edge = ClampToEdge(center, direction, margin);
                DrawEdgeArrow(edge, direction, entry.Color);

                float distance = Vector2.Distance(world, player.transform.position);
                string label = string.IsNullOrEmpty(entry.Label)
                    ? Mathf.RoundToInt(distance) + "m"
                    : entry.Label + " " + Mathf.RoundToInt(distance) + "m";
                DrawLabel(edge, label, entry.Color, 26f);
            }
        }

        private static void DrawLabel(Vector2 screenPos, string text, Color color, float yOffset)
        {
            Color saved = GUI.color;
            GUI.color = color;
            GUI.Label(new Rect(screenPos.x - 75f, screenPos.y - BoxSize * 0.5f - 20f - yOffset, 180f, 20f),
                text, _labelStyle);
            GUI.color = saved;
        }

        /// <summary>下落陷阱是否已经脱离顶部（掉落中/已掉落）。</summary>
        private static bool IsDropperReleased(StalactiteDropper dropper, BuildingEntity entity)
        {
            try
            {
                if (_droppedField == null)
                {
                    _droppedField = typeof(StalactiteDropper).GetField("dropped",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                }

                if (_droppedField != null && (bool)_droppedField.GetValue(dropper))
                {
                    return true;
                }

                WorldGeneration gen = WorldGeneration.world;
                if (gen != null && entity != null && gen.GetBlock(entity.blockPlacedOn) == 0)
                {
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        private static Vector3 DropTarget(Vector3 world)
        {
            WorldGeneration gen = WorldGeneration.world;
            if (gen == null)
            {
                return world;
            }

            Vector2Int pos = gen.WorldToBlockPos(world);
            int limit = pos.y - 40;

            for (int y = pos.y - 1; y >= limit; y--)
            {
                if (gen.GetBlock(new Vector2Int(pos.x, y)) != 0)
                {
                    // 方块坐标要转回世界坐标，否则会画向地图原点
                    Vector2 hit = gen.BlockToWorldPos(new Vector2Int(pos.x, y));
                    return new Vector3(hit.x, hit.y + 0.5f, world.z);
                }
            }

            return new Vector3(world.x, world.y - 40f, world.z);
        }

        /// <summary>钟乳石/冰锥/碎颅者：橙色垂直虚线 + 落点处黄色箭头。</summary>
        private static void DrawDropLine(Entry entry, Camera camera)
        {
            Vector3 from3 = camera.WorldToScreenPoint(entry.DropFrom);
            Vector3 to3 = camera.WorldToScreenPoint(entry.DropTo);
            if (from3.z <= 0f || to3.z <= 0f)
            {
                return;
            }

            Vector2 a = new Vector2(from3.x, Screen.height - from3.y);
            Vector2 b = new Vector2(to3.x, Screen.height - to3.y);

            DrawDashedLine(a, b, DropLineColor, 10f, 8f, 0f, 3f);

            Vector2 direction = (b - a).sqrMagnitude > 1f ? (b - a).normalized : Vector2.down;
            DrawArrowAt(Vector2.Lerp(a, b, 0.92f), direction, DropArrowColor);
        }

        /// <summary>橙色虚线圆（地雷爆炸范围）。</summary>
        private static void DrawDashedCircle(Vector3 center, float radius, Color color, Camera camera)
        {
            const int segments = 48;
            Vector2 prev = Vector2.zero;
            bool hasPrev = false;

            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 world = center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
                Vector3 screen = camera.WorldToScreenPoint(world);
                if (screen.z <= 0f)
                {
                    hasPrev = false;
                    continue;
                }

                Vector2 point = new Vector2(screen.x, Screen.height - screen.y);
                if (hasPrev && (i % 2 == 0))
                {
                    DrawLine(prev, point, color);
                }

                prev = point;
                hasPrev = true;
            }
        }

        private static void DrawAim(Entry entry, Camera camera)        {
            Vector3 aimFrom = camera.WorldToScreenPoint(entry.AimFrom);
            Vector3 targetPoint = entry.AimAtPlayer && CurrentPlayer != null
                ? CurrentPlayer.transform.position
                : entry.AimTo;
            Vector3 aimTo = camera.WorldToScreenPoint(targetPoint);
            if (aimFrom.z <= 0f || aimTo.z <= 0f)
            {
                return;
            }

            Vector2 a = new Vector2(aimFrom.x, Screen.height - aimFrom.y);
            Vector2 b = new Vector2(aimTo.x, Screen.height - aimTo.y);

            Color aimColor = entry.Danger ? AimDangerColor : AimColor;
            float width = entry.Danger ? 5f : 3f;

            if (entry.AimStyle == 1)
            {
                // 炮塔：两条平行虚线（玩家正站在射线上时加粗变亮）+ 橙色来袭箭头
                DrawDashedLine(a, b, aimColor, 10f, 8f, 5f, width);
                DrawDashedLine(a, b, aimColor, 10f, 8f, -5f, width);
                DrawArrowsAlong(a, b, new Color(1f, 0.62f, 0.15f), 4);
                return;
            }

            // 音波炮：一条细线 + 沿途多个箭头
            DrawLine(a, b, aimColor);
            DrawArrowsAlong(a, b, aimColor, 5);
        }

        private static void DrawDashedLine(Vector2 from, Vector2 to, Color color, float dash, float gap, float offset,
            float width = 3f)
        {
            Vector2 delta = to - from;
            float length = delta.magnitude;
            if (length < 1f)
            {
                return;
            }

            Vector2 direction = delta / length;
            Vector2 side = new Vector2(-direction.y, direction.x) * offset;
            Vector2 start = from + side;
            float step = dash + gap;

            for (float travelled = 0f; travelled < length; travelled += step)
            {
                float end = Mathf.Min(travelled + dash, length);
                DrawLine(start + direction * travelled, start + direction * end, color, width);
            }
        }

        private static void DrawArrowsAlong(Vector2 from, Vector2 to, Color color, int count)
        {
            Vector2 delta = to - from;
            if (delta.sqrMagnitude < 4f)
            {
                return;
            }

            Vector2 direction = delta.normalized;
            for (int i = 1; i <= count; i++)
            {
                float t = (float)i / (count + 1);
                DrawArrowAt(Vector2.Lerp(from, to, t), direction, color);
            }
        }

        private static void DrawArrowAt(Vector2 tip, Vector2 direction, Color color)
        {
            Vector2 back = tip - direction * 12f;
            Vector2 side = new Vector2(-direction.y, direction.x) * 7f;
            DrawLine(back + side, tip, color);
            DrawLine(back - side, tip, color);
        }

        private static Vector2 ClampToEdge(Vector2 center, Vector2 direction, float margin)
        {
            float left = margin;
            float top = margin;
            float right = Screen.width - margin;
            float bottom = Screen.height - margin;

            float tx = float.MaxValue;
            float ty = float.MaxValue;

            if (direction.x > 0.001f)
            {
                tx = (right - center.x) / direction.x;
            }
            else if (direction.x < -0.001f)
            {
                tx = (left - center.x) / direction.x;
            }

            if (direction.y > 0.001f)
            {
                ty = (bottom - center.y) / direction.y;
            }
            else if (direction.y < -0.001f)
            {
                ty = (top - center.y) / direction.y;
            }

            float t = Mathf.Min(tx, ty);
            if (t <= 0f || float.IsInfinity(t))
            {
                return center;
            }

            Vector2 point = center + direction * t;
            point.x = Mathf.Clamp(point.x, left, right);
            point.y = Mathf.Clamp(point.y, top, bottom);
            return point;
        }

        private static void DrawEdgeArrow(Vector2 edge, Vector2 direction, Color color)
        {
            Vector2 dir = direction.normalized;
            Vector2 back = edge - dir * 16f;
            Vector2 side = new Vector2(-dir.y, dir.x);

            DrawLine(edge, back + side * 10f, color);
            DrawLine(edge, back - side * 10f, color);
            DrawLine(back + side * 10f, back - side * 10f, color);
        }

        internal static void DebugTestGui()
        {
            if (_debugTexture == null)
            {
                _debugTexture = Ui.MakeTexture(Color.magenta);
            }

            GUI.DrawTexture(new Rect(Screen.width * 0.1f, Screen.height * 0.45f, Screen.width * 0.8f, 8f), _debugTexture);
        }

        private static void EnsureAssets()
        {
            if (_texture == null)
            {
                _texture = Ui.MakeTexture(Color.white);
            }

            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label);
                _labelStyle.font = Ui.Font;
                _labelStyle.fontSize = 13;
                _labelStyle.normal.textColor = Color.white;
                _labelStyle.alignment = TextAnchor.MiddleCenter;
            }
        }

        private static Camera FindGameCamera()
        {
            Camera camera = Camera.main;
            if (camera != null && camera.targetTexture == null)
            {
                return camera;
            }

            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null && cameras[i].targetTexture == null && cameras[i].isActiveAndEnabled)
                {
                    return cameras[i];
                }
            }

            return camera;
        }

        private static void DrawLine(Vector2 from, Vector2 to, Color color, float width = 3f)
        {
            Vector2 delta = to - from;
            float length = delta.magnitude;
            if (length < 2f)
            {
                return;
            }

            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            Matrix4x4 savedMatrix = GUI.matrix;
            Color savedColor = GUI.color;

            GUI.color = color;
            GUIUtility.RotateAroundPivot(angle, from);
            GUI.DrawTexture(new Rect(from.x, from.y - width * 0.5f, length, width), _texture);
            GUI.matrix = savedMatrix;
            GUI.color = savedColor;
        }

        private static void DrawBox(Vector2 center, float size, Color color)
        {
            Color savedColor = GUI.color;
            GUI.color = color;

            float half = size * 0.5f;
            GUI.DrawTexture(new Rect(center.x - half, center.y - half, size, 2f), _texture);
            GUI.DrawTexture(new Rect(center.x - half, center.y + half - 2f, size, 2f), _texture);
            GUI.DrawTexture(new Rect(center.x - half, center.y - half, 2f, size), _texture);
            GUI.DrawTexture(new Rect(center.x + half - 2f, center.y - half, 2f, size), _texture);

            GUI.color = savedColor;
        }

        private static void Refresh(Body player, bool showMonsters, bool showTraps)
        {
            Entries.Clear();

            WorldGeneration world = WorldGeneration.world;
            int worldId = world != null ? world.GetInstanceID() : 0;
            if (worldId != _cacheWorldId)
            {
                _cacheWorldId = worldId;
                ClassCache.Clear();
            }

            float range = Mathf.Clamp(Range, 10f, 600f);
            float rangeSqr = range * range;
            Vector3 playerPos = player.transform.position;

            // 清理过期的「已脱离」记录，避免字典无限增长
            if (DropDetachedAt.Count > 0 && Time.unscaledTime >= _dropCleanupAt)
            {
                _dropCleanupAt = Time.unscaledTime + 10f;
                List<int> stale = null;
                foreach (KeyValuePair<int, float> pair in DropDetachedAt)
                {
                    if (Time.unscaledTime - pair.Value > 15f)
                    {
                        if (stale == null)
                        {
                            stale = new List<int>();
                        }

                        stale.Add(pair.Key);
                    }
                }

                if (stale != null)
                {
                    for (int i = 0; i < stale.Count; i++)
                    {
                        DropDetachedAt.Remove(stale[i]);
                    }
                }
            }

            BuildingEntity[] entities = UnityEngine.Object.FindObjectsOfType<BuildingEntity>();
            for (int i = 0; i < entities.Length; i++)
            {
                BuildingEntity entity = entities[i];
                if (entity == null)
                {
                    continue;
                }

                Vector3 position = entity.transform.position;
                if ((position - playerPos).sqrMagnitude > rangeSqr)
                {
                    continue;
                }

                string label = !string.IsNullOrEmpty(entity.fullName) ? entity.fullName : entity.id;

                Info info;
                int instanceId = entity.GetInstanceID();
                if (!ClassCache.TryGetValue(instanceId, out info))
                {
                    info = Classify(entity);
                    if (ClassCache.Count > 3000)
                    {
                        ClassCache.Clear();
                    }

                    ClassCache[instanceId] = info;
                }

                if (info.Kind == 0 || Disabled.Contains(info.Category))
                {
                    continue;
                }

                if (info.Kind == 1)
                {
                    if (!showMonsters)
                    {
                        continue;
                    }

                    Entries.Add(new Entry
                    {
                        Entity = entity,
                        World = position,
                        Color = TierColor(entity),
                        Label = label
                    });
                    continue;
                }

                if (info.Kind != 2 || !showTraps)
                {
                    continue;
                }

                Entry trap = new Entry
                {
                    Entity = entity,
                    World = position,
                    Color = TrapColor,
                    Label = label
                };

                TurretScript turret = entity.GetComponent<TurretScript>();
                if (turret != null && turret.barrel != null)
                {
                    trap.HasAim = true;
                    trap.AimFrom = turret.barrel.position;
                    trap.AimTo = TurretAimPoint(turret);
                    trap.AimStyle = 1;
                    trap.Danger = IsInTurretLine(turret, playerPos);
                }

                SoundCannon cannon = entity.GetComponent<SoundCannon>();
                if (cannon != null)
                {
                    trap.HasAim = true;
                    trap.AimFrom = position;
                    trap.AimAtPlayer = true;
                    trap.AimTo = playerPos;
                    trap.AimStyle = 2;
                }

                // 钟乳石 / 冰锥 / 碎颅者：从本体垂直落到地面的虚线 + 黄色箭头
                // 脱离顶部后不再预警，只保留 5 秒追踪，然后彻底移除
                StalactiteDropper dropper = entity.GetComponent<StalactiteDropper>();
                if (dropper != null)
                {
                    if (IsDropperReleased(dropper, entity))
                    {
                        int id = entity.GetInstanceID();
                        float first;
                        if (!DropDetachedAt.TryGetValue(id, out first))
                        {
                            first = Time.unscaledTime;
                            DropDetachedAt[id] = first;
                        }

                        if (Time.unscaledTime - first > 5f)
                        {
                            continue;
                        }
                    }
                    else
                    {
                        trap.HasDrop = true;
                        trap.DropFrom = position;
                        trap.DropTo = DropTarget(position);
                    }
                }

                // 地雷 / 枪用地雷：爆炸范围
                if (entity.GetComponent<MineScript>() != null || entity.GetComponent<GunmineScript>() != null)
                {
                    trap.MineRadius = MineRange;
                }

                Entries.Add(trap);
            }

            // 近的先画，最多保留 60 个，避免刷屏
            Entries.Sort(delegate(Entry a, Entry b)
            {
                float da = (a.World - playerPos).sqrMagnitude;
                float db = (b.World - playerPos).sqrMagnitude;
                return da.CompareTo(db);
            });

            if (Entries.Count > 60)
            {
                Entries.RemoveRange(60, Entries.Count - 60);
            }
        }

        private static bool IsInTurretLine(TurretScript turret, Vector3 playerPos)
        {
            try
            {
                Vector2 origin = turret.barrel.position;
                Vector2 direction = ((Vector2)turret.transform.right * turret.transform.localScale.x).normalized;
                Vector2 toPlayer = (Vector2)playerPos - origin;

                float along = Vector2.Dot(toPlayer, direction);
                if (along <= 0f || along > 100f)
                {
                    return false;
                }

                float perpendicular = Mathf.Abs(Vector2.Dot(toPlayer, new Vector2(-direction.y, direction.x)));
                return perpendicular < 1.5f;
            }
            catch
            {
                return false;
            }
        }

        private static Vector3 TurretAimPoint(TurretScript turret)
        {
            Vector2 origin = turret.barrel.position;
            Vector2 direction = turret.transform.right * turret.transform.localScale.x;

            try
            {
                // 游戏里炮塔的侦测/开火距离约 100，射线本身按 200 打；这里放宽到 200，
                // 否则炮塔离得远时红线会在屏幕外就被截断，看不到真正会打到哪。
                RaycastHit2D[] hits = Physics2D.RaycastAll(origin, direction, 200f,
                    LayerMask.GetMask("Ground", "Body", "Limb"));

                float distance = 200f;
                for (int i = 0; i < hits.Length; i++)
                {
                    if (hits[i].transform == null || hits[i].transform == turret.transform)
                    {
                        continue;
                    }

                    if (hits[i].transform.gameObject.layer == 6)
                    {
                        distance = hits[i].distance;
                        break;
                    }
                }

                return origin + direction * distance;
            }
            catch
            {
                return origin + direction * 12f;
            }
        }

        private static Info Classify(BuildingEntity entity)
        {
            Info info = new Info();

            if (entity.GetComponent<TraderScript>() != null)
            {
                info.Kind = 0;
                info.Category = string.Empty;
                return info;
            }

            if (entity.animal)
            {
                info.Kind = 1;
                info.Category = CreatureCategory(entity);
                return info;
            }

            if (!IsHazard(entity))
            {
                info.Kind = 0;
                info.Category = string.Empty;
                return info;
            }

            info.Kind = 2;
            info.Category = TrapCategory(entity);
            return info;
        }

        private static string IdOf(BuildingEntity entity)
        {
            return !string.IsNullOrEmpty(entity.id)
                ? entity.id.ToLowerInvariant()
                : entity.gameObject.name.ToLowerInvariant();
        }

        private static string CreatureCategory(BuildingEntity entity)
        {
            string id = IdOf(entity);

            if (id.Contains("thornbackelder"))
            {
                return "thornbackelder";
            }

            if (id.Contains("thornback"))
            {
                return "thornbackyoung";
            }

            if (id.Contains("shadecrawler"))
            {
                return "shadecrawler";
            }

            if (id.Contains("tick"))
            {
                return "tick";
            }

            if (id.Contains("crystal"))
            {
                return "crystalenemy";
            }

            if (id.Contains("guard"))
            {
                return "guard";
            }

            return "othercreature";
        }

        private static string TrapCategory(BuildingEntity entity)
        {
            if (entity.GetComponent<TurretScript>() != null || entity.GetComponent<CeilingTurret>() != null)
            {
                return "turret";
            }

            if (entity.GetComponent<MineScript>() != null || entity.GetComponent<GunmineScript>() != null)
            {
                return "mine";
            }

            if (entity.GetComponent<BearTrap>() != null)
            {
                return "beartrap";
            }

            if (entity.GetComponent<FanTrap>() != null)
            {
                return "fan";
            }

            if (entity.GetComponent<SpikeStabberScript>() != null)
            {
                return "spike";
            }

            if (entity.GetComponent<StalactiteDropper>() != null)
            {
                return "stalactite";
            }

            if (entity.GetComponent<SawbladeScript>() != null)
            {
                return "saw";
            }

            if (entity.GetComponent<LaserDroneScript>() != null)
            {
                return "drone";
            }

            if (entity.GetComponent<SoundCannon>() != null)
            {
                return "cannon";
            }

            if (entity.GetComponent<CoilScript>() != null)
            {
                return "coil";
            }

            return "othertrap";
        }

        private static bool IsHazard(BuildingEntity entity)
        {
            return entity.GetComponent<BearTrap>() != null
                   || entity.GetComponent<FanTrap>() != null
                   || entity.GetComponent<MineScript>() != null
                   || entity.GetComponent<GunmineScript>() != null
                   || entity.GetComponent<SawbladeScript>() != null
                   || entity.GetComponent<SpikeStabberScript>() != null
                   || entity.GetComponent<StalactiteDropper>() != null
                   || entity.GetComponent<TurretScript>() != null
                   || entity.GetComponent<CeilingTurret>() != null
                   || entity.GetComponent<LaserDroneScript>() != null
                   || entity.GetComponent<SoundCannon>() != null
                   || entity.GetComponent<CoilScript>() != null
                   || entity.GetComponent<GroundGlass>() != null
                   || entity.GetComponent<BarbedFence>() != null
                   || entity.GetComponent<GrabberPlant>() != null
                   || entity.GetComponent<BloodSuckerScript>() != null
                   || entity.GetComponent<PusSackScript>() != null;
        }

        private static Color TierColor(BuildingEntity entity)
        {
            string id = !string.IsNullOrEmpty(entity.id)
                ? entity.id.ToLowerInvariant()
                : entity.gameObject.name.ToLowerInvariant();

            if (id.Contains("thornbackelder") || id.Contains("crystalenemy") || id.Contains("guard"))
            {
                return HighColor;
            }

            if (id.Contains("thornback") || id.Contains("shadecrawler") || id.Contains("spider"))
            {
                return MidColor;
            }

            if (id.Contains("tick"))
            {
                return LowColor;
            }

            return MidColor;
        }
    }
}
