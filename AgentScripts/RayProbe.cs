using UnityEngine; using System.Text;
// Pour une grille de points de l'écran : distance de la première surface touchée (ou « fond » si rien avant la limite d'affichage).
public static class RayProbe { public static string Run(){ var cam=Camera.main; var sb=new StringBuilder($"limite d'affichage {cam.farClipPlane} m\n");
  for(int y=8;y>=0;y--){ for(int x=0;x<=12;x++){ var r=cam.ViewportPointToRay(new Vector3(x/12f,y/8f,0)); sb.Append(Physics.Raycast(r,out var h,cam.farClipPlane)?$"{h.distance,5:0.0}":"  ---"); } sb.Append('\n'); } return sb.ToString(); } }
