using UnityEngine; using PlongeeVR; using System.Threading.Tasks;
// Montre la main droite et sa lampe de près, sous un angle donné (l'aperçu clavier est mis en pause).
public static class HandView { public static async Task<string> Run(float yaw,float pitch,float dist){ var d=Object.FindFirstObjectByType<DiverController>(); var p=Object.FindFirstObjectByType<DesktopPreview>(); p.enabled=false;
  var cam=d.head; var rot=cam.rotation*Quaternion.Euler(pitch,yaw,0); d.rightHand.SetPositionAndRotation(cam.position+cam.forward*dist, rot); await Task.Delay(400); return "ok"; } }
