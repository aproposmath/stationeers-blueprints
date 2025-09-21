using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using Assets.Scripts;
using Assets.Scripts.Inventory;
using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Items;
using Assets.Scripts.Serialization;
using Assets.Scripts.Util;
using Objects.Structures;
using UnityEngine;

namespace StationeersBlueprints
{
    static class Blueprints
    {
        static MultiConstructor ItemSteelFrames;
        static Structure StructureFrame;
        static Dictionary<int, BluePrintBuildStatus> Status =
            new Dictionary<int, BluePrintBuildStatus>();
        public static Dictionary<int, BlueprintSaveData> BlueprintsByHash =
            new Dictionary<int, BlueprintSaveData>();

        public static Structure Register(BlueprintSaveData Data)
        {
            L.Debug("Creating blueprint from data");
            // Parts = Data.Parts;

            var worldManager = WorldManager.Instance;
            var worldPrefabs = worldManager.SourcePrefabs;

            if (ItemSteelFrames == null)
                ItemSteelFrames =
                    worldPrefabs.Where(f => f != null && f?.PrefabName == "ItemSteelFrames").First()
                    as MultiConstructor;

            if (StructureFrame == null)
                StructureFrame =
                    worldPrefabs.Where(f => f != null && f?.PrefabName == "StructureFrame").First()
                    as Structure;

            Structure newBlueprint =
                PrefabPatches.CopyPrefab(StructureFrame, Data.Name, ItemSteelFrames) as Structure;

            newBlueprint.PrefabName = Data.Name;
            newBlueprint.PrefabHash = Animator.StringToHash(newBlueprint.PrefabName);
            newBlueprint.RotationAxis = RotationAxis.All;
            newBlueprint.AllowedRotations = AllowedRotations.All;
            newBlueprint.Renderers.Clear();
            L.Debug($"Creating blueprint with {Data.Parts.Length} parts");

            GameObject preview = null;
            L.Debug("Instantiated preview object");
            newBlueprint.BuildStates = new List<BuildState>();

            foreach (BlueprintPart part in Data.Parts)
            {
                L.Debug($"Adding part with hash {part.PrefabHash}");
                var partPrefab = worldPrefabs.Where(f => f?.PrefabHash == part.PrefabHash).First();
                if (partPrefab == null)
                {
                    L.Log($"Could not find prefab for part with hash {part.PrefabHash}");
                    continue;
                }
                var partObject = Object.Instantiate(partPrefab.Blueprint);

                L.Debug($"Instantiated part object: {partObject}");
                if (preview == null)
                    preview = partObject;
                else
                    partObject.transform.SetParent(preview.transform);
                partObject.transform.localPosition = part.LocalPosition;
                partObject.transform.localRotation = part.LocalRotation;
                Structure partStructure = partPrefab as Structure;
                if (partStructure?.BuildStates?.Count > 0)
                    newBlueprint.BuildStates.AddRange(partStructure.BuildStates);
                // newBlueprint.Renderers.AddRange(partPrefab.Renderers);
            }
            newBlueprint.BuildStates = MergeBuildStates(newBlueprint.BuildStates);

            newBlueprint.Blueprint = preview;

            newBlueprint.BuildStates[0].Tool.ToolEntry = ItemSteelFrames;
            ItemSteelFrames.Constructables.Add(newBlueprint);

            L.Debug($"Build states: {newBlueprint.BuildStates.Count}");
            BlueprintsByHash[newBlueprint.PrefabHash] = Data;
            return newBlueprint;

            // worldPrefabs.Add(this);
            // L.Debug("Added blueprint to world prefabs");
        }

        public static List<BuildState> MergeBuildStates(List<BuildState> other)
        {
            List<BuildState> merged = new List<BuildState>();
            Dictionary<(int, int), BuildState> stateMap = new Dictionary<(int, int), BuildState>();

            foreach (var oriState in other)
            {
                var state = JsonUtility.FromJson<BuildState>(JsonUtility.ToJson(oriState));
                var tool = state.Tool;
                var entry1 = tool.ToolEntry?.PrefabHash ?? 0;
                var entry2 = tool.ToolEntry2?.PrefabHash ?? 0;
                if (!stateMap.ContainsKey((entry1, entry2)))
                {
                    stateMap[(entry1, entry2)] = state;
                    merged.Add(state);
                    L.Log($"Add state tool hashes ${entry1}, ${entry2}");
                    continue;
                }

                L.Log($"Merge state tool hashes ${entry1}, ${entry2}");
                var mTool = stateMap[(entry1, entry2)].Tool;
                if (mTool.EntryTime + tool.EntryTime > 30)
                {
                    L.Log($"Too long build time, not merging");
                    stateMap[(entry1, entry2)] = state;
                    continue;
                }

                for (int i = 0; i < 2; i++)
                {
                    Stackable entry = (i == 0 ? tool.ToolEntry : tool.ToolEntry2) as Stackable;
                    Stackable mEntry = (i == 0 ? mTool.ToolEntry : mTool.ToolEntry2) as Stackable;

                    if (entry == null || mEntry == null)
                        continue;

                    if (tool.EntryTime + mTool.EntryTime > 30)
                    {
                        L.Log($"Too long build time, not merging");
                        stateMap[(entry1, entry2)] = state;
                        break;
                    }

                    int quantity = (i == 0 ? tool.EntryQuantity : tool.EntryQuantity2);
                    int mQuantity = (i == 0 ? mTool.EntryQuantity : mTool.EntryQuantity2);

                    if (quantity + mQuantity > entry.MaxQuantity)
                    {
                        L.Log($"Too many items, not merging");
                        stateMap[(entry1, entry2)] = state;
                        continue;
                    }

                    mTool.EntryTime += tool.EntryTime;
                    if (i == 0)
                        mTool.EntryQuantity += quantity;
                    else
                        mTool.EntryQuantity2 += quantity;
                }
            }
            return merged;
        }

        public static void Save(string name, float radius)
        {
            L.Debug($"Saving blueprint {name} with radius {radius}");
            var position = InventoryManager.ParentPosition;
            L.Debug($"Player position: {position}");
            position[1] -= 1.0f; // Eye level

            // Snap to uneven coordinates (large grid)
            position[0] = position[0] + 3 - position[0] % 2.0f;
            position[1] = position[1] + 3 - position[1] % 2.0f;
            position[2] = position[2] + 3 - position[2] % 2.0f;
            L.Debug($"Shifted player position: {position}");

            Vector3 minPos = new Vector3(Mathf.Infinity, Mathf.Infinity, Mathf.Infinity);

            var parts = new List<BlueprintPart>();

            GridController.AllStructuresPool.ForEach(
                delegate(Structure s)
                {
                    L.Debug(
                        $"Checking structure with hash {s.PrefabHash} at position {s.transform.position}, distance {Vector3.Distance(s.transform.position, position)}"
                    );
                    if (Vector3.Distance(s.transform.position, position) <= radius)
                    {
                        parts.Add(
                            new BlueprintPart()
                            {
                                PrefabHash = s.PrefabHash,
                                LocalPosition = s.transform.position,
                                LocalRotation = s.transform.rotation,
                            }
                        );
                        Frame frame = s as Frame;

                        if (frame != null)
                        {
                            minPos = Vector3.Min(minPos, s.GetWorldGrid(s.transform.position));
                        }
                        L.Debug(
                            $"Found structure with hash {s.PrefabHash} at position {s.transform.position}"
                        );
                    }
                }
            );
            L.Debug($"Found {parts.Count} parts");

            if (parts.Count == 0)
                throw new System.Exception("No parts found within given radius");

            // Vector3 maxPos = new Vector3(
            //     Mathf.NegativeInfinity,
            //     Mathf.NegativeInfinity,
            //     Mathf.NegativeInfinity
            // );
            // Vector3 minPos = new Vector3(Mathf.Infinity, Mathf.Infinity, Mathf.Infinity);
            // foreach (var part in parts)
            // {
            //     LargeStructure s = Prefab.Find(part.PrefabHash) as LargeStructure;
            //     if (s == null)
            //         continue;
            //     minPos = Vector3.Min(minPos, part.LocalPosition);
            //     maxPos = Vector3.Max(maxPos, part.LocalPosition);
            // }
            //
            // L.Debug($"Min position: {minPos}, max position: {maxPos}");
            //
            // var shift = (minPos + maxPos) / 2;
            // L.Debug($"mean: {shift}");
            // shift.x = minPos.x;
            // // shift.x = Mathf.Round(shift.x / 2) * 2;
            // // shift.y = Mathf.Round(shift.y / 2) * 2;
            // // shift.z = Mathf.Round(shift.z / 2) * 2;
            //
            // L.Debug($"shifted to: {shift}");
            //
            foreach (var part in parts)
            {
                part.LocalPosition -= minPos;
                L.Debug($"Part {part.PrefabHash} at local position {part.LocalPosition}");
            }

            var blueprintData = new BlueprintSaveData() { Name = name, Parts = parts.ToArray() };

            DirectoryInfo di = new DirectoryInfo(Settings.CurrentData.SavePath + "/blueprints");
            if (!di.Exists)
                di.Create();
            blueprintData.SaveXml(
                Settings.CurrentData.SavePath + "/blueprints/" + blueprintData.Name + ".xml"
            );

            L.Log($"Saved blueprint {name} with {blueprintData.Parts.Length} parts.");
        }
    }

    public class BlueprintPart
    {
        public int PrefabHash;
        public Vector3 LocalPosition;
        public Quaternion LocalRotation;
    }

    [XmlRoot]
    public class BlueprintSaveData
    {
        [XmlAttribute]
        public string Name;

        [XmlArray("Parts")]
        public BlueprintPart[] Parts;
    }

    public class BluePrintBuildStatus
    {
        public List<Structure> Parts = new List<Structure>();
        public Dictionary<int, Structure> PartMap = new Dictionary<int, Structure>();
    }
}
