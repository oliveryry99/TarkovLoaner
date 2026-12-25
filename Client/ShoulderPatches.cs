using EFT;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TarkovLoaner.Client;

internal static class ShoulderPatches
{
    private static readonly Dictionary<string, List<GameObject>> Attached = [];
    private static AssetBundle? bundle;
    private static GameObject? prefab;

    internal static void Load(string folder)
    {
        string file = Path.Combine(folder, "loaner_patch.bundle");
        bundle = AssetBundle.LoadFromFile(file);
        if (bundle) prefab = bundle!.LoadAsset("loaner_patch")?.TryCast<GameObject>();
        if (!prefab) Hunt.Logger.LogWarning($"Missing collector shoulder prefab in {file}.");
    }

    internal static void Attach(Player bot, bool debug)
    {
        if (!prefab || Attached.ContainsKey(bot.ProfileId)) return;
        var bones = bot.PlayerBones;
        if (!bones) return;
        var arms = bones!.Upperarms;
        var elbows = bones.Forearms;
        if (arms == null || elbows == null || arms.Length < 2 || elbows.Length < 2) return;
        if (!arms[0] || !arms[1] || !elbows[0] || !elbows[1]) return;
        var patches = new List<GameObject>(2);
        for (int i = 0; i < 2; i++)
        {
            var arm = arms[i];
            var down = elbows[i].position - arm.position;
            // Work in the current pose so mirrored arm bones need no fixed Euler offsets.
            var outward = Vector3.ProjectOnPlane(arm.position - arms[1 - i].position, down);
            if (down.sqrMagnitude < .01f || outward.sqrMagnitude < .001f) continue;
            var normal = outward.normalized;
            var patch = Object.Instantiate(prefab!, arm, false);
            patch.transform.position = arm.position + down * .36f + normal * .087f;
            patch.transform.rotation = Quaternion.LookRotation(-normal, -down);
            patch.transform.GetChild(0).gameObject.layer = arm.gameObject.layer;
            patches.Add(patch);
        }
        if (patches.Count == 0) return;
        Attached.Add(bot.ProfileId, patches);
        if (debug) Hunt.Logger.LogInfo($"Collector {Attached.Count} insignia attached to {patches.Count} sleeves.");
    }

    internal static void Clear()
    {
        foreach (var patches in Attached.Values)
            foreach (var patch in patches)
                if (patch) Object.Destroy(patch);
        Attached.Clear();
    }
}
