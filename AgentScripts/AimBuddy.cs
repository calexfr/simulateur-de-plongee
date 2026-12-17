using UnityEngine; using PlongeeVR; using System.Threading.Tasks;
public static class AimBuddy { public static async Task<string> Run(){ var p=Object.FindFirstObjectByType<DesktopPreview>(); var cam=Camera.main.transform; string s="";
  float end=Time.realtimeSinceStartup+1.5f; while(Time.realtimeSinceStartup<end){ var d=Object.FindFirstObjectByType<RemoteDiver>(); if(d==null) return "pas de binome"; var v=d.transform.position+d.transform.forward*-.6f-cam.position; p.yaw=Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg; p.pitch=-Mathf.Asin(v.normalized.y)*Mathf.Rad2Deg; s=$"yaw={p.yaw:0} pitch={p.pitch:0} dist={v.magnitude:0.0}"; await Task.Yield(); }
  return s; } }
