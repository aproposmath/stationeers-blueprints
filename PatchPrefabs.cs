using System.Collections.Generic;
using System.IO;
using System.Linq;
using Assets.Scripts.Objects;
using Assets.Scripts.Serialization;
using Assets.Scripts.Util;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StationeersBlueprints
{
    [HarmonyPatch]
    static class PrefabPatches
    {
        // inspired by https://github.com/spacebuilder2020/MoreCablesMod/blob/main/MoreCables.cs#L129
        // public static List<Blueprint> Blueprints = new List<Blueprint>();

        [HarmonyPatch(typeof(Prefab), "LoadAll"), HarmonyPrefix]
        private static void Prefab_Load_All_Prefix()
        {
            L.Log("Patching Prefab.LoadAll to add blueprints as prefabs");
            var worldManager = WorldManager.Instance;
            L.Log($"WorldManager instance: {worldManager}");
            var fabs = worldManager.SourcePrefabs;
            L.Log($"Found {fabs.Count} source prefabs");

            // foreach (var fab in fabs)
            // {
            //     if (fab == null)
            //         continue;
            //     L.Log($"Prefab: {fab}");
            //     L.Log($"\t{fab.PrefabName} (hash: {fab.PrefabHash})");
            // }

            Structure frame =
                fabs.Where(f => f != null && f.PrefabName == "StructureFrame").First() as Structure;

            Thing steelFramesItem = fabs.Where(f => f != null && f.PrefabName == "ItemSteelFrames")
                .First();
            L.Log(
                $"Found steel frame prefab: {steelFramesItem} of type {steelFramesItem.GetType()}"
            );

            var dirInfo = new DirectoryInfo(Settings.CurrentData.SavePath + "/blueprints");
            if (dirInfo.Exists)
            {
                foreach (var f in dirInfo.GetFiles())
                {
                    if (f.Extension != ".xml")
                        continue;

                    L.Log($"Loading blueprint from {f.FullName}");
                    BlueprintSaveData loadedBpData = XmlSerialization.LoadOrNull<BlueprintSaveData>(
                        f.FullName
                    );
                    Structure loadedBp = Blueprints.Register(loadedBpData);
                    fabs.Add(loadedBp);
                    L.Log($"Added custom prefab: {loadedBp}");
                }
            }
        }

        private static List<GameObject> copies = new List<GameObject>();

        // taken from https://github.com/spacebuilder2020/MoreCablesMod/blob/main/MoreCables.cs#L88
        public static T CopyPrefab<T>(T srcPrefab, string prefabName, MultiConstructor toolItem)
            where T : Thing
        {
            var prefab = Object.Instantiate(srcPrefab);
            copies.Add(prefab.gameObject);

            prefab.PrefabName = prefabName;
            prefab.name = prefab.PrefabName; //The name needs to be reset and due to how saving and tooltips work, this must match the prefab name.

            prefab.Renderers.Clear(); //Due to how dynamic loading works, objects will become awake so you need to clear the attached renderers.  Warning, do not delete them or that will break the game!

            prefab.PrefabHash = Animator.StringToHash(prefab.PrefabName); //Once the PrefabName has been defined, a new hash must be generated.

            if (prefab is DynamicThing) //If your base prefab is a dynamic thing, you need to turn physics back off since by default when an object is created, it is woken up but for our usecase, we need a sleeping item.
            {
                Traverse.Create(prefab).Field("_slotStateDirty").SetValue(false);
                Traverse.Create(prefab).Field("_staticParent").SetValue(true);
            }

            if (prefab is MultiConstructor item)
            {
                item.Constructables.Clear(); //Clear existing Constructables, we will register new Constructables when each of the structures are loaded.
            }

            if (prefab is Structure structure && toolItem)
            {
                structure.BuildStates[0].Tool.ToolEntry = toolItem; //If a prefab is a structure, a copy must be taken of the tool item for creating a new item varient of the structure.
                toolItem.Constructables.Add(structure); //For a lot of structures, there is one item that is shared between all
            }

            copies.Add(prefab.gameObject); //We also need to save the gameobject so we can inactivate it later.

            return prefab;
        }

        public static async UniTaskVoid SpawnBlueprint(Structure structure)
        {
            BlueprintSaveData bpData = Blueprints.BlueprintsByHash[structure.PrefabHash];
            OnServer.Destroy(structure);

            for (int i = 0; i < bpData.Parts.Length; i++)
            {
                L.Log($"Waiting a few frames before spawning part {i}");
                await UniTask.NextFrame();
                var part = bpData.Parts[i];
                var location = structure.Position + structure.Rotation * part.LocalPosition;
                var rotation = structure.Rotation * part.LocalRotation;

                L.Log(
                    $"Spawning part {i} with hash {part.PrefabHash} at {location} with rotation {rotation.eulerAngles}"
                );

                Structure newStructure = Thing.Create<Structure>(
                    part.PrefabHash,
                    location,
                    rotation
                );

                newStructure.Direction = Quaternion.identity;
                newStructure.LocalGrid = structure.LocalGrid;
                newStructure.OwnerClientId = structure.OwnerClientId;

                L.Log($"Spawned structure: {newStructure}");

                await UniTask.NextFrame();
                L.Log($"Building part {i}");
                newStructure.UpdateBuildStateAndVisualizer(newStructure.BuildStates.Count - 1);
                L.Log(
                    $"Set structure to fully built: {newStructure.CurrentBuildStateIndex} / {newStructure.BuildStates.Count - 1}"
                );
            }
        }

        [HarmonyPatch(typeof(Structure), "CurrentBuildStateIndex")]
        [HarmonyPatch(MethodType.Setter)]
        [HarmonyPostfix]
        public static void Structure_CurrentBuildStateIndex_Setter_Postfix(Structure __instance)
        {
            if (__instance.CurrentBuildStateIndex != __instance.BuildStates.Count - 1)
                return;
            if (!Blueprints.BlueprintsByHash.ContainsKey(__instance.PrefabHash))
                return;

            // we just finished building a bluepring -> spawn the real thing
            L.Log($"Finished building blueprint {__instance.PrefabName}");
            SpawnBlueprint(__instance).Forget();
        }
    }
}
