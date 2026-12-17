using UnityEngine; using PlongeeVR; using System.Threading.Tasks; using System.Reflection;
public static class BuddyView { public static async Task<string> Run(){
  var dc=Object.FindFirstObjectByType<DiverController>(); var ses=Object.FindFirstObjectByType<DiveSession>();
  if(ses.Ended) typeof(DiveSession).GetMethod("Restart",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(ses,null);
  var cc=dc.GetComponent<CharacterController>(); cc.enabled=false; dc.transform.position=new Vector3(-3.5f,-3.0f,-0.5f); cc.enabled=true;
  await Task.Delay(300); dc.State.TrimNeutral(dc.Depth);
  var p=Object.FindFirstObjectByType<DesktopPreview>(); var cam=Camera.main.transform; string s="";
  float end=Time.realtimeSinceStartup+2f; while(Time.realtimeSinceStartup<end){ var d=Object.FindFirstObjectByType<RemoteDiver>(); var v=d.transform.position+d.transform.forward*-.7f-cam.position; p.yaw=Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg; p.pitch=-Mathf.Asin(v.normalized.y)*Mathf.Rad2Deg-8; s=$"dist={v.magnitude:0.0} prof={dc.Depth:0.0} fin={ses.Ended}"; await Task.Yield(); }
  return s; } }
