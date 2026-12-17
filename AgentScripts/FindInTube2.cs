using UnityEngine; using PlongeeVR;
public static class FindInTube2 { public static string Run(){ var ax=GameObject.Find("Cheminée").GetComponent<CaveLight>().axis;
  float Dist(Vector3 p){ float b=99; for(int i=0;i<ax.Length-1;i++){ var a=ax[i]; var ab=ax[i+1]-a; float t=Mathf.Clamp01(Vector3.Dot(p-a,ab)/ab.sqrMagnitude); b=Mathf.Min(b,Vector3.Distance(p,a+ab*t)); } return b; }
  var mf=GameObject.Find("Recif_-1_-4").GetComponent<MeshFilter>(); var v=mf.sharedMesh.vertices; var c=mf.sharedMesh.colors; var b=new Bounds(); bool init=false; Color col=Color.black;
  for(int i=0;i<v.Length;i++){ var p=mf.transform.TransformPoint(v[i]); if(Dist(p)<1.9f){ if(!init){ b=new Bounds(p,Vector3.zero); init=true; col=c[i]; } else b.Encapsulate(p); } }
  float w=PlongeeVR.DiverController.FindFirstObjectByType<DiverController>()!=null?0:0;
  return $"boite {b.min} .. {b.max}, couleur {col}"; } }
