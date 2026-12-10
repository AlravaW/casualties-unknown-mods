using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Newtonsoft.Json;
using UnityEngine;

namespace CasualtiesStorage
{
    /// <summary>
    /// 次元仓库的存盘。
    ///
    /// 重要教训（1.0.1 修的 bug）：换层时游戏会把世界里的物品全部销毁，我们的容器也在其中。
    /// 旧版容器重建后「已加载」标记还是 true，于是拿一个空容器去覆盖存档 → 东西全没。
    /// 现在：
    ///   · 容器一重建就强制从存档重新加载；
    ///   · 每次写盘先轮转备份（storage.json → .bak1..bak5），再怎么出错都能回退；
    ///   · 内容一变就立刻写（不再等 2 秒），把丢失窗口压到最小；
    ///   · 读档时如果主文件是空的、备份里有东西，自动改用备份。
    /// </summary>
    internal static class StoragePersistence
    {
        [Serializable]
        internal class SavedItem
        {
            public string id;
            public float condition = 1f;
            public int rounds = -1;      // AmmoScript.rounds
            public int magRounds = -1;   // GunScript.roundsInMag
            public bool hasMag;
            public int chamber = -1;     // GunScript.RoundInChamber
            public List<SavedItem> children;
        }

        [Serializable]
        internal class StorageData
        {
            public List<SavedItem> items = new List<SavedItem>();
        }

        private const int BackupCount = 5;
        private const float CheckInterval = 0.3f;

        private static bool _loaded;
        private static bool _loading;
        private static string _lastSignature = string.Empty;
        private static float _nextCheck;
        private static int _knownCount = -1;

        internal static string FilePath
        {
            get { return Path.Combine(Paths.ConfigPath, "CasualtiesStorage", "storage.json"); }
        }

        /// <summary>容器是新造出来的时候调用：清掉「已加载」标记并立刻从存档恢复。</summary>
        internal static void OnContainerCreated()
        {
            _loaded = false;
            _lastSignature = string.Empty;
            LoadIfNeeded();
        }

        /// <summary>容器是空的就危险，先别写盘（除非上次也是空的）。</summary>
        internal static void LoadIfNeeded()
        {
            if (_loaded || _loading)
            {
                return;
            }

            _loading = true;
            _loaded = true;

            try
            {
                if (StorageContainer.Instance == null)
                {
                    return;
                }

                StorageData data = ReadBest(out string source);
                if (data == null || data.items == null || data.items.Count == 0)
                {
                    _knownCount = 0;
                    _lastSignature = Signature();
                    return;
                }

                int count = 0;
                for (int i = 0; i < data.items.Count; i++)
                {
                    Item item = Build(data.items[i]);
                    if (item != null)
                    {
                        StorageContainer.Attach(StorageContainer.Instance, item);
                        count++;
                    }
                }

                _knownCount = count;
                _lastSignature = Signature();
                Plugin.Log.LogInfo("次元仓库已从存档恢复 " + count + " 件物品（" + source + "）");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("次元仓库读档失败：" + e.Message);
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>优先读主文件；主文件空/坏了就退到最新的备份。</summary>
        private static StorageData ReadBest(out string source)
        {
            source = FilePath;

            StorageData data = TryRead(FilePath);
            if (data != null && data.items != null && data.items.Count > 0)
            {
                return data;
            }

            for (int i = 1; i <= BackupCount; i++)
            {
                string backup = FilePath + ".bak" + i;
                StorageData backupData = TryRead(backup);
                if (backupData != null && backupData.items != null && backupData.items.Count > 0)
                {
                    source = backup;
                    Plugin.Log.LogWarning("次元仓库主存档为空/损坏，已改用备份 " + Path.GetFileName(backup)
                                          + "（" + backupData.items.Count + " 件）");
                    return backupData;
                }
            }

            return data;
        }

        private static StorageData TryRead(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return null;
                }

                return JsonConvert.DeserializeObject<StorageData>(json);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("读取 " + Path.GetFileName(path) + " 失败：" + e.Message);
                return null;
            }
        }

        /// <summary>每帧调：内容一变就写盘。</summary>
        internal static void Tick()
        {
            if (StorageContainer.Instance == null || _loading)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now < _nextCheck)
            {
                return;
            }

            _nextCheck = now + CheckInterval;

            string signature = Signature();
            if (signature != _lastSignature)
            {
                _lastSignature = signature;
                Save();
            }
        }

        internal static void Save()
        {
            Save(false);
        }

        internal static void Save(bool force)
        {
            if (!_loaded || StorageContainer.Instance == null)
            {
                return;
            }

            try
            {
                StorageData data = new StorageData();
                List<Item> items = StorageContainer.Contents();
                for (int i = 0; i < items.Count; i++)
                {
                    SavedItem saved = Capture(items[i], 0);
                    if (saved != null)
                    {
                        data.items.Add(saved);
                    }
                }

                // 保护：上次明明有东西，这次一个都没有 → 多半是容器被游戏销毁了，别覆盖存档
                if (!force && data.items.Count == 0 && _knownCount > 0)
                {
                    Plugin.Log.LogWarning("次元仓库内容突然变空（上次 " + _knownCount + " 件），已跳过这次写盘，存档保持原样");
                    return;
                }

                string directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json = JsonConvert.SerializeObject(data, Formatting.Indented);
                string temp = FilePath + ".tmp";

                if (File.Exists(FilePath))
                {
                    for (int i = BackupCount - 1; i >= 1; i--)
                    {
                        string from = i == 1 ? FilePath : FilePath + ".bak" + (i - 1);
                        string to = FilePath + ".bak" + i;
                        if (File.Exists(from))
                        {
                            if (File.Exists(to))
                            {
                                File.Delete(to);
                            }

                            File.Copy(from, to, true);
                        }
                    }
                }

                File.WriteAllText(temp, json);
                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                }

                File.Move(temp, FilePath);

                _knownCount = data.items.Count;
                Plugin.Log.LogInfo("次元仓库已保存 " + data.items.Count + " 件物品");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("次元仓库写盘失败：" + e.Message);
            }
        }

        private static SavedItem Capture(Item item, int depth)
        {
            if (item == null || depth > 3)
            {
                return null;
            }

            SavedItem saved = new SavedItem
            {
                id = item.id,
                condition = item.condition
            };

            try
            {
                AmmoScript ammo = item.GetComponent<AmmoScript>();
                if (ammo != null)
                {
                    saved.rounds = ammo.rounds;
                }

                GunScript gun = item.GetComponent<GunScript>();
                if (gun != null)
                {
                    saved.magRounds = gun.roundsInMag;
                    saved.hasMag = gun.hasMag;
                    saved.chamber = (int)gun.roundInChamber;
                }
            }
            catch
            {
            }

            Container container = item.GetComponent<Container>();
            if (container != null && container.transform.childCount > 0)
            {
                saved.children = new List<SavedItem>();
                Transform root = container.transform;
                for (int i = 0; i < root.childCount; i++)
                {
                    Item child = root.GetChild(i).GetComponent<Item>();
                    SavedItem savedChild = Capture(child, depth + 1);
                    if (savedChild != null)
                    {
                        saved.children.Add(savedChild);
                    }
                }
            }

            return saved;
        }

        private static Item Build(SavedItem saved)
        {
            if (saved == null || string.IsNullOrEmpty(saved.id))
            {
                return null;
            }

            GameObject go;
            try
            {
                go = Utils.Create(saved.id, StorageContainer.Instance.transform.position, 0f);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("次元仓库还原物品失败（" + saved.id + "）：" + e.Message);
                return null;
            }

            if (go == null)
            {
                return null;
            }

            Item item = go.GetComponent<Item>();
            if (item == null)
            {
                UnityEngine.Object.Destroy(go);
                return null;
            }

            try
            {
                item.condition = Mathf.Clamp01(saved.condition);

                if (saved.rounds >= 0)
                {
                    AmmoScript ammo = go.GetComponent<AmmoScript>();
                    if (ammo != null)
                    {
                        ammo.rounds = Mathf.Clamp(saved.rounds, 0, Mathf.Max(0, ammo.maxRounds));
                    }
                }

                if (saved.magRounds >= 0)
                {
                    GunScript gun = go.GetComponent<GunScript>();
                    if (gun != null)
                    {
                        gun.roundsInMag = Mathf.Clamp(saved.magRounds, 0, Mathf.Max(0, gun.magCapacity));
                        gun.hasMag = saved.hasMag;
                        if (saved.chamber >= 0)
                        {
                            gun.roundInChamber = (GunScript.RoundInChamber)saved.chamber;
                        }
                    }
                }

                Container container = go.GetComponent<Container>();
                if (container != null && saved.children != null)
                {
                    for (int i = 0; i < saved.children.Count; i++)
                    {
                        Item child = Build(saved.children[i]);
                        if (child != null)
                        {
                            StorageContainer.Attach(container, child);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("次元仓库还原物品属性失败（" + saved.id + "）：" + e.Message);
            }

            return item;
        }

        private static string Signature()
        {
            if (StorageContainer.Instance == null)
            {
                return string.Empty;
            }

            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            AppendSignature(StorageContainer.Instance.transform, builder, 0);
            return builder.ToString();
        }

        private static void AppendSignature(Transform parent, System.Text.StringBuilder builder, int depth)
        {
            if (depth > 3)
            {
                return;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Item item = parent.GetChild(i).GetComponent<Item>();
                if (item == null)
                {
                    continue;
                }

                builder.Append(item.id);
                builder.Append('|');
                builder.Append(((int)(item.condition * 100f)).ToString());
                builder.Append(';');

                Container container = item.GetComponent<Container>();
                if (container != null)
                {
                    builder.Append('[');
                    AppendSignature(container.transform, builder, depth + 1);
                    builder.Append(']');
                }
            }
        }
    }
}
