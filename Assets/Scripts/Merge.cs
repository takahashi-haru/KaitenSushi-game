using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 同じ材質の部品を1つにまとめて、描く回数を減らす（重さ対策）。
public static class Merge
{
    // holder の下の部品をまとめる。keep に当てはまる部品（動かすもの）は、そのままにする
    public static void Children(Transform holder, System.Predicate<Transform> keep = null)
    {
        var groups = new Dictionary<(Material, ShadowCastingMode), List<CombineInstance>>();
        var used = new List<MeshRenderer>();
        var toLocal = holder.worldToLocalMatrix;
        foreach (var r in holder.GetComponentsInChildren<MeshRenderer>(true))
        {
            var f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable || (keep != null && keep(r.transform))) continue;
            var materials = r.sharedMaterials;
            for (int i = 0; i < f.sharedMesh.subMeshCount; i++)
            {
                var key = (materials[Mathf.Min(i, materials.Length - 1)], r.shadowCastingMode);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = i, transform = toLocal * r.localToWorldMatrix });
            }
            used.Add(r);
        }
        foreach (var pair in groups)
        {
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(pair.Value.ToArray(), true, true);
            var go = new GameObject("Merged " + pair.Key.Item1.name);
            go.transform.SetParent(holder, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = pair.Key.Item1;
            renderer.shadowCastingMode = pair.Key.Item2;
        }
        foreach (var r in used)
        {
            var go = r.gameObject;
            var f = go.GetComponent<MeshFilter>();
            Remove(r);
            Remove(f);
            if (go.transform.childCount == 0 && go.transform != holder) Remove(go);
        }
    }

    static void Remove(Object o)
    {
        if (Application.isPlaying) Object.Destroy(o);
        else Object.DestroyImmediate(o);
    }
}
