using UnityEngine; using PlongeeVR; using System.Linq;
public static class BuddyCheck { public static string Run(){ var m=Object.FindFirstObjectByType<BuddyManager>(); var cam=Camera.main.transform;
  var r=Object.FindObjectsByType<RemoteDiver>(FindObjectsSortMode.None).Where(d=>d.gameObject.activeInHierarchy).ToArray();
  return $"binômes={m.Count} cam={cam.position} "+string.Join(" | ",r.Select(d=>$"{d.name} pos={d.transform.position} yaw={d.transform.eulerAngles.y:0} cou={d.head.localEulerAngles.y:0} texte={d.label.text.Replace("\n"," ")}")); } }
