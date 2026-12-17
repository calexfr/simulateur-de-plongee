using UnityEngine; using PlongeeVR; using System.Threading.Tasks; using System.Text;
public static class NeckCheck { public static async Task<string> Run(){ var sb=new StringBuilder(); var d=Object.FindFirstObjectByType<RemoteDiver>();
  float t0=Time.realtimeSinceStartup, next=0, maxNeck=0; while(Time.realtimeSinceStartup-t0<21f){ float t=Time.realtimeSinceStartup-t0; float neck=Mathf.DeltaAngle(0,d.head.localEulerAngles.y); maxNeck=Mathf.Max(maxNeck,Mathf.Abs(neck));
    if(t>=next){ next+=0.5f; var f=d.head.forward; sb.Append($"{t,4:0.0}s regard={Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg,5:0} corps={d.transform.eulerAngles.y,4:0} cou={neck,4:0}\n"); } await Task.Yield(); }
  return $"cou max {maxNeck:0}°\n"+sb; } }
