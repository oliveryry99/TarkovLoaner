using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class LoanerArt
{
    const string Folder = "Assets/Loaner/";
    const string CoinKey = "mods/tarkovloaner/sigil_coin.bundle";
    const string PatchKey = "loaner_patch.bundle";
    static readonly string Output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/LoanerArt"));

    static T Save<T>(T value, string key) where T : Object
    {
        string path = Folder + key + ".asset";
        value.name = key;
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!existing)
        {
            AssetDatabase.CreateAsset(value, path);
            return value;
        }
        EditorUtility.CopySerialized(value, existing);
        Object.DestroyImmediate(value);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    static Material Finish(string key, float metallic, float gloss)
    {
        var material = new Material(Shader.Find("Standard"));
        if (key == "edge")
            material.color = new Color(.83f, .61f, .32f);
        else
        {
            var source = Path.Combine(Application.dataPath, "../../src/TarkovLoaner/Artwork", key + ".png");
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!tex.LoadImage(File.ReadAllBytes(source))) throw new InvalidDataException(source);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 4;
            material.mainTexture = Save(tex, key + "_map");
            material.color = key == "coin" ? new Color(.76f, .70f, .61f) : new Color(.81f, .76f, .69f);
        }
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Glossiness", gloss);
        return Save(material, key + "_finish");
    }

    // Face toward the preview camera (-Z). Bend the patch around the sleeve.
    static Mesh Disc(bool coin)
    {
        int segments = coin ? 192 : 48;
        var positions = new List<Vector3>();
        var uv = new List<Vector2>();
        var faces = new List<int>();
        var rim = new List<int>();
        Vector2 Radial(int i) => new Vector2(Mathf.Cos(i * Mathf.PI * 2 / segments), Mathf.Sin(i * Mathf.PI * 2 / segments));
        int rings = coin ? 1 : 6;
        foreach (int sign in coin ? new[] { -1, 1 } : new[] { -1 })
        {
            int center = positions.Count;
            positions.Add(new Vector3(0, 0, coin ? sign * .0018f : 0));
            uv.Add(Vector2.one * .5f);
            for (int ring = 1; ring <= rings; ring++)
            {
                int start = positions.Count;
                for (int i = 0; i < segments; i++)
                {
                    var p = Radial(i) * ((float)ring / rings);
                    float x = p.x * .0425f;
                    positions.Add(coin ? new Vector3(p.x * .0206f, p.y * .0206f, sign * .0018f)
                        : new Vector3(x, p.y * .0425f, .09f - Mathf.Sqrt(.09f * .09f - x * x)));
                    uv.Add(new Vector2(.5f - sign * p.x * .497f, .5f + p.y * .497f));
                    int a = start + i, b = start + (i + 1) % segments;
                    if (sign > 0) (a, b) = (b, a);
                    if (ring == 1) faces.AddRange(new[] { center, b, a });
                    else faces.AddRange(new[] { a - segments, b, a, a - segments, b - segments, b });
                }
            }
        }
        if (coin)
        {
            int offset = positions.Count;
            for (int i = 0; i < segments; i++)
            {
                var p = Radial(i);
                float r = i % 2 == 0 ? .021f : .02081f;
                positions.Add(new Vector3(p.x * .0206f, p.y * .0206f, -.0018f));
                positions.Add(new Vector3(p.x * r, p.y * r, -.00142f));
                positions.Add(new Vector3(p.x * r, p.y * r, .00142f));
                positions.Add(new Vector3(p.x * .0206f, p.y * .0206f, .0018f));
                for (int j = 0; j < 4; j++) uv.Add(new Vector2((float)i / segments, j / 3f));
                for (int j = 0; j < 3; j++)
                {
                    int a = offset + i * 4 + j, b = offset + (i + 1) % segments * 4 + j;
                    rim.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }
        }
        var mesh = new Mesh();
        mesh.SetVertices(positions);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = coin ? 2 : 1;
        mesh.SetTriangles(faces, 0);
        if (coin) mesh.SetTriangles(rim, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    static AssetBundleBuild Build(bool coin)
    {
        string name = coin ? "sigil_coin" : "loaner_patch";
        string file = Folder + name + ".prefab";
        var root = new GameObject(name);
        var model = new GameObject("Face");
        model.transform.SetParent(root.transform, false);
        model.AddComponent<MeshFilter>().sharedMesh = Save(Disc(coin), name + "_mesh");
        var renderer = model.AddComponent<MeshRenderer>();
        if (coin)
        {
            renderer.sharedMaterials = new[] { Finish("coin", .32f, .53f), Finish("edge", .56f, .53f) };
            model.AddComponent<BoxCollider>().size = new Vector3(.039f, .039f, .0036f);
            model.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var pivot = root.AddComponent<PreviewPivot>();
            pivot.pivotRotation = Quaternion.Euler(-76, -16, 0);
            pivot.Icon = new PreviewPivot.IconSettings { rotation = Quaternion.Euler(-68, -18, 0), boundsScale = .91f };
        }
        else
        {
            renderer.sharedMaterial = Finish("patch", 0, .14f);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
        PrefabUtility.SaveAsPrefabAsset(root, file);
        Object.DestroyImmediate(root);
        return new AssetBundleBuild { assetBundleName = coin ? CoinKey : PatchKey, assetNames = new[] { file } };
    }

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (!AssetDatabase.IsValidFolder("Assets/Loaner")) AssetDatabase.CreateFolder("Assets", "Loaner");
        Directory.CreateDirectory(Output);
        var builds = new[] { Build(true), Build(false) };
        AssetDatabase.SaveAssets();
        var manifest = BuildPipeline.BuildAssetBundles(new BuildAssetBundlesParameters
        {
            outputPath = Output,
            bundleDefinitions = builds,
            options = BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,
            targetPlatform = BuildTarget.StandaloneWindows64
        });
        if (!manifest || manifest.GetAllAssetBundles().Length != 2 ||
            manifest.GetAllAssetBundles().Any(k => manifest.GetAllDependencies(k).Length > 0))
            throw new InvalidDataException("Loaner bundle dependencies");
        var light = new GameObject("Key").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(34, 25, 0);
        light.intensity = 1.35f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.gray;
        var cam = new GameObject("Preview").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.12f, .12f, .12f);
        cam.nearClipPlane = .001f;
        cam.farClipPlane = 2f;
        cam.fieldOfView = 15;
        cam.allowHDR = false;
        foreach (var def in builds)
        {
            var bundle = AssetBundle.LoadFromFile(Path.Combine(Output, def.assetBundleName));
            var obj = Object.Instantiate(bundle.LoadAllAssets<GameObject>().Single());
            var renderer = obj.GetComponentInChildren<MeshRenderer>();
            bool coin = def.assetBundleName == CoinKey;
            var pivot = obj.GetComponent<PreviewPivot>();
            if (!renderer.sharedMaterial.mainTexture || !renderer.sharedMaterial.shader.isSupported ||
                obj.GetComponentsInChildren<Transform>().Any(t => t.GetComponents<Component>().Any(c => !c)) ||
                coin != (bool)obj.GetComponentInChildren<Collider>() || coin != (bool)pivot)
                throw new InvalidDataException(def.assetBundleName);
            obj.transform.rotation = coin ? pivot.Icon.rotation : Quaternion.identity;
            var bounds = renderer.bounds;
            float distance = Mathf.Max(bounds.extents.x, bounds.extents.y) / (.91f * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2));
            cam.transform.position = bounds.center - Vector3.forward * (distance + bounds.extents.z);
            var target = RenderTexture.GetTemporary(384, 384, 24);
            cam.targetTexture = target;
            cam.Render();
            RenderTexture.active = target;
            var image = new Texture2D(384, 384, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 384, 384), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(Output, coin ? "coin.png" : "patch.png"), image.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(obj);
            bundle.Unload(true);
        }
        Debug.Log("Loaner models reloaded and rendered");
    }
}
