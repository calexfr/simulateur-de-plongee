using UnityEngine;
// Ce que touche le regard en un point de l'écran : objet, distance, et ombre (alpha des sommets) au point touché.
public static class RayHit { public static string Run(float vx,float vy){ var cam=Camera.main; var r=cam.ViewportPointToRay(new Vector3(vx,vy,0)); if(!Physics.Raycast(r,out var h,cam.farClipPlane)) return "rien";
  string s=$"{h.collider.name} a {h.distance:0.0} m, point {h.point}, normale {h.normal}";
  var mc=h.collider as MeshCollider; if(mc!=null&&mc.sharedMesh!=null&&mc.sharedMesh.isReadable&&h.triangleIndex>=0){ var m=mc.sharedMesh; var c=m.colors; var t=m.triangles; int i=h.triangleIndex*3; if(c.Length>0){ var b=h.barycentricCoordinate; var col=c[t[i]]*b.x+c[t[i+1]]*b.y+c[t[i+2]]*b.z; s+=$", couleur {col}"; } }
  return s; } }
