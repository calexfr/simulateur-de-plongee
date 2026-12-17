using System.Text; using System.Linq; using UnityEngine; using PlongeeVR;
// Cherche les objets du décor dont des sommets sont à l'intérieur du conduit de la cheminée.
public static class FindInTube { public static string Run(){ var cave=GameObject.Find("Cheminée").GetComponent<CaveLight>(); var ax=cave.axis; var sb=new StringBuilder();
  float Dist(Vector3 p){ float b=99; for(int i=0;i<ax.Length-1;i++){ var a=ax[i]; var ab=ax[i+1]-a; float t=Mathf.Clamp01(Vector3.Dot(p-a,ab)/ab.sqrMagnitude); b=Mathf.Min(b,Vector3.Distance(p,a+ab*t)); } return b; }
  foreach(var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)){ if(mf.sharedMesh==null||mf.name=="Cheminée") continue; var r=mf.GetComponent<Renderer>(); if(r==null||!r.bounds.Intersects(new Bounds(new Vector3(-12,-12,-55),new Vector3(20,16,8)))) continue;
    var v=mf.sharedMesh.vertices; var used=new bool[v.Length]; foreach(var t in mf.sharedMesh.triangles) used[t]=true; var m=mf.transform.localToWorldMatrix; int n=0; Vector3 first=Vector3.zero; float best=99;
    for(int i=0;i<v.Length;i++){ if(!used[i]) continue; var p=m.MultiplyPoint3x4(v[i]); float d=Dist(p); if(d<1.9f){ if(n==0) first=p; n++; } best=Mathf.Min(best,d); }
    if(n>0) sb.Append($"{mf.name} ({mf.transform.parent?.name}) : {n} sommets dans le conduit, ex {first}\n"); }
  return sb.Length>0?sb.ToString():"rien"; } }
