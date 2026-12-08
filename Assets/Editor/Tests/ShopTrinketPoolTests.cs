using System.Collections.Generic;
using System.Reflection;
using Nevergreen.Data;
using Nevergreen.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Nevergreen.Tests
{
    public class ShopTrinketPoolTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();

        [TearDown]
        public void Teardown()
        {
            GameDatabase.SetInstanceForTesting(null);

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                var obj = _createdObjects[i];
                if (obj != null && !EditorUtility.IsPersistent(obj))
                {
                    Object.DestroyImmediate(obj);
                }
            }
            _createdObjects.Clear();
        }

        private TrinketData CreateTrinket(string id, string displayName)
        {
            var trinket = ScriptableObject.CreateInstance<TrinketData>();
            trinket.trinketId = id;
            trinket.displayName = displayName;
            _createdObjects.Add(trinket);
            return trinket;
        }

        private TrinketDatabase SetupDatabase(List<TrinketData> common, List<TrinketData> uncommon)
        {
            var trinketDb = ScriptableObject.CreateInstance<TrinketDatabase>();
            _createdObjects.Add(trinketDb);

            SetPrivateField(trinketDb, "commonTrinkets", new List<TrinketData>(common));
            SetPrivateField(trinketDb, "uncommonTrinkets", new List<TrinketData>(uncommon));

            var gameDb = GameDatabase.CreateForTesting(trinkets: trinketDb);
            _createdObjects.Add(gameDb);
            GameDatabase.SetInstanceForTesting(gameDb);

            return trinketDb;
        }

        private ShopUIController CreateShopController(int slotCount, out List<TrinketInventoryDropHandler> slots, out List<TextMeshProUGUI> priceTexts)
        {
            var root = new GameObject("ShopUI_Test");
            _createdObjects.Add(root);

            var controller = root.AddComponent<ShopUIController>();

            slots = new List<TrinketInventoryDropHandler>(slotCount);
            priceTexts = new List<TextMeshProUGUI>(slotCount);

            for (int i = 0; i < slotCount; i++)
            {
                var slotGo = new GameObject($"ShopSlot_{i}");
                slotGo.transform.SetParent(root.transform);
                var dropHandler = slotGo.AddComponent<TrinketInventoryDropHandler>();
                slots.Add(dropHandler);

                var priceGo = new GameObject($"PriceText_{i}");
                priceGo.transform.SetParent(root.transform);
                var tmp = priceGo.AddComponent<TextMeshProUGUI>();
                priceTexts.Add(tmp);
            }

            var prefabGo = new GameObject("TrinketUIItemPrefab_Test");
            _createdObjects.Add(prefabGo);
            prefabGo.AddComponent<Image>();
            var trinketUiPrefab = prefabGo.AddComponent<TrinketUIItem>();

            SetPrivateField(controller, "shopSlots", slots);
            SetPrivateField(controller, "priceTexts", priceTexts);
            SetPrivateField(controller, "trinketUIPrefab", trinketUiPrefab);
            SetPrivateField(controller, "trinketEquipPanels", new List<GameObject>());

            return controller;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Expected private field '{fieldName}' on {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static List<TrinketData> CollectSpawnedTrinkets(List<TrinketInventoryDropHandler> slots)
        {
            var results = new List<TrinketData>();
            foreach (var slot in slots)
            {
                var item = slot.GetComponentInChildren<TrinketUIItem>();
                if (item != null && item.TrinketData != null)
                {
                    results.Add(item.TrinketData);
                }
            }
            return results;
        }

        [Test]
        public void Initialize_WithSufficientPool_ProducesNoDuplicateTrinkets()
        {
            var common = new List<TrinketData>
            {
                CreateTrinket("c1", "Common 1"),
                CreateTrinket("c2", "Common 2"),
                CreateTrinket("c3", "Common 3"),
                CreateTrinket("c4", "Common 4"),
            };
            var uncommon = new List<TrinketData>
            {
                CreateTrinket("u1", "Uncommon 1"),
                CreateTrinket("u2", "Uncommon 2"),
                CreateTrinket("u3", "Uncommon 3"),
                CreateTrinket("u4", "Uncommon 4"),
            };
            SetupDatabase(common, uncommon);

            for (int seed = 1; seed <= 20; seed++)
            {
                Random.InitState(seed);
                var controller = CreateShopController(6, out var slots, out var priceTexts);
                controller.Initialize(70f, 30f, 15, 30, 40, 70, new List<PartyMemberInfo>());

                var spawned = CollectSpawnedTrinkets(slots);
                Assert.AreEqual(6, spawned.Count, $"Expected 6 trinkets on seed {seed}.");

                var seenIds = new HashSet<string>();
                foreach (var t in spawned)
                {
                    Assert.IsTrue(seenIds.Add(t.trinketId), $"Duplicate trinket '{t.trinketId}' appeared on seed {seed}.");
                }
            }
        }

        [Test]
        public void Initialize_WhenPoolExhausted_MarksRemainingSlotsSoldOutWithoutDuplicates()
        {
            var common = new List<TrinketData>
            {
                CreateTrinket("c1", "Common 1"),
                CreateTrinket("c2", "Common 2"),
            };
            var uncommon = new List<TrinketData>
            {
                CreateTrinket("u1", "Uncommon 1"),
            };
            SetupDatabase(common, uncommon);

            Random.InitState(42);
            var controller = CreateShopController(6, out var slots, out var priceTexts);
            controller.Initialize(70f, 30f, 15, 30, 40, 70, new List<PartyMemberInfo>());

            var spawned = CollectSpawnedTrinkets(slots);
            Assert.AreEqual(3, spawned.Count);

            var seenIds = new HashSet<string>();
            foreach (var t in spawned)
            {
                Assert.IsTrue(seenIds.Add(t.trinketId));
            }

            int soldOutCount = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                var item = slots[i].GetComponentInChildren<TrinketUIItem>();
                if (item == null)
                {
                    Assert.AreEqual("SOLD OUT", priceTexts[i].text);
                    soldOutCount++;
                }
            }
            Assert.AreEqual(3, soldOutCount);
        }

        [Test]
        public void Initialize_WhenCommonPoolEmpty_FallsBackToUncommonTier()
        {
            var uncommon = new List<TrinketData>
            {
                CreateTrinket("u1", "Uncommon 1"),
                CreateTrinket("u2", "Uncommon 2"),
                CreateTrinket("u3", "Uncommon 3"),
                CreateTrinket("u4", "Uncommon 4"),
            };
            SetupDatabase(new List<TrinketData>(), uncommon);

            Random.InitState(7);
            var controller = CreateShopController(6, out var slots, out var priceTexts);
            controller.Initialize(70f, 30f, 15, 30, 40, 70, new List<PartyMemberInfo>());

            var spawned = CollectSpawnedTrinkets(slots);
            Assert.AreEqual(4, spawned.Count);

            var seenIds = new HashSet<string>();
            for (int i = 0; i < slots.Count; i++)
            {
                var item = slots[i].GetComponentInChildren<TrinketUIItem>();
                if (item != null)
                {
                    Assert.IsTrue(seenIds.Add(item.TrinketData.trinketId));
                    int parsedCost = int.Parse(priceTexts[i].text);
                    Assert.GreaterOrEqual(parsedCost, 40);
                    Assert.LessOrEqual(parsedCost, 70);
                }
                else
                {
                    Assert.AreEqual("SOLD OUT", priceTexts[i].text);
                }
            }
        }

        [Test]
        public void Initialize_WhenUncommonPoolEmpty_FallsBackToCommonTier()
        {
            var common = new List<TrinketData>
            {
                CreateTrinket("c1", "Common 1"),
                CreateTrinket("c2", "Common 2"),
                CreateTrinket("c3", "Common 3"),
                CreateTrinket("c4", "Common 4"),
            };
            SetupDatabase(common, new List<TrinketData>());

            Random.InitState(11);
            var controller = CreateShopController(6, out var slots, out var priceTexts);
            controller.Initialize(70f, 30f, 15, 30, 40, 70, new List<PartyMemberInfo>());

            var spawned = CollectSpawnedTrinkets(slots);
            Assert.AreEqual(4, spawned.Count);

            var seenIds = new HashSet<string>();
            for (int i = 0; i < slots.Count; i++)
            {
                var item = slots[i].GetComponentInChildren<TrinketUIItem>();
                if (item != null)
                {
                    Assert.IsTrue(seenIds.Add(item.TrinketData.trinketId));
                    int parsedCost = int.Parse(priceTexts[i].text);
                    Assert.GreaterOrEqual(parsedCost, 15);
                    Assert.LessOrEqual(parsedCost, 30);
                }
                else
                {
                    Assert.AreEqual("SOLD OUT", priceTexts[i].text);
                }
            }
        }

        [Test]
        public void Initialize_DoesNotMutateTrinketDatabasePools()
        {
            var common = new List<TrinketData>
            {
                CreateTrinket("c1", "Common 1"),
                CreateTrinket("c2", "Common 2"),
                CreateTrinket("c3", "Common 3"),
                CreateTrinket("c4", "Common 4"),
            };
            var uncommon = new List<TrinketData>
            {
                CreateTrinket("u1", "Uncommon 1"),
                CreateTrinket("u2", "Uncommon 2"),
                CreateTrinket("u3", "Uncommon 3"),
                CreateTrinket("u4", "Uncommon 4"),
            };
            var db = SetupDatabase(common, uncommon);

            Random.InitState(99);
            var controller = CreateShopController(6, out _, out _);
            controller.Initialize(70f, 30f, 15, 30, 40, 70, new List<PartyMemberInfo>());

            Assert.AreEqual(4, db.CommonTrinkets.Count);
            Assert.AreEqual(4, db.UncommonTrinkets.Count);
            CollectionAssert.AreEqual(common, db.CommonTrinkets);
            CollectionAssert.AreEqual(uncommon, db.UncommonTrinkets);
        }

        [Test]
        public void Initialize_RespectsTierWeightsWhileBothPoolsNonEmpty()
        {
            var common = new List<TrinketData>();
            var uncommon = new List<TrinketData>();
            for (int i = 0; i < 6; i++)
            {
                common.Add(CreateTrinket($"c{i}", $"Common {i}"));
                uncommon.Add(CreateTrinket($"u{i}", $"Uncommon {i}"));
            }
            SetupDatabase(common, uncommon);

            Random.InitState(12345);
            int commonPicks = 0;
            const int trials = 100;

            for (int t = 0; t < trials; t++)
            {
                var controller = CreateShopController(1, out var slots, out _);
                controller.Initialize(70f, 30f, 15, 30, 40, 70, new List<PartyMemberInfo>());

                var spawned = CollectSpawnedTrinkets(slots);
                Assert.AreEqual(1, spawned.Count);
                if (spawned[0].trinketId.StartsWith("c"))
                {
                    commonPicks++;
                }
            }

            Assert.GreaterOrEqual(commonPicks, 50, $"Expected ~70 common picks out of {trials}, got {commonPicks}.");
            Assert.LessOrEqual(commonPicks, 90, $"Expected ~70 common picks out of {trials}, got {commonPicks}.");
        }
    }
}

