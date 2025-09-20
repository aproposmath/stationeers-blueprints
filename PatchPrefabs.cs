using Assets.Scripts.Objects;
using HarmonyLib;

namespace StationeersBlueprints
{
    [HarmonyPatch]
    static class PrefabPatches
    {
        // inspired by https://github.com/spacebuilder2020/MoreCablesMod/blob/main/MoreCables.cs#L129
        [HarmonyPatch(typeof(Prefab), "LoadAll"), HarmonyPrefix]
        private static void Prefab_Load_All_Prefix()
        {
            L.Log("Patching Prefab.LoadAll to add blueprints as prefabs");
        }
    }
}
