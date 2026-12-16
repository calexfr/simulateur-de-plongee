using System.Text; using UnityEngine; using UnityEditor;
public static class Bones { public static string Run(){ var g=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Hands/1.8.1/HandVisualizer/Models/LeftHand.fbx"); var sb=new StringBuilder();
 foreach(var t in g.GetComponentsInChildren<Transform>()) sb.AppendLine($"{t.name} p={t.position} up={t.up} fwd={t.forward} s={t.lossyScale.x}");
 foreach(var r in g.GetComponentsInChildren<SkinnedMeshRenderer>()) sb.AppendLine($"SMR {r.name} v={r.sharedMesh.vertexCount} colors={r.sharedMesh.colors.Length} b={r.bounds}");
 return sb.ToString(); } }
