using System.Collections.Generic; using System.Text; using System.Threading.Tasks; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using PlongeeVR;
public static class PlayTest {
  static DiverController D=>Object.FindFirstObjectByType<DiverController>();
  static async Task Hold(Key[] keys,float seconds){ float end=Time.time+seconds; while(Time.time<end){ InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(keys)); await Task.Yield(); } InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState()); await Task.Yield(); }
  public static async Task<string> Wall(){ var sb=new StringBuilder(); Time.timeScale=4; var p=Object.FindFirstObjectByType<DesktopPreview>(); var cc=D.GetComponent<CharacterController>(); foreach(var z in new[]{6f,-30f,40f,-70f}){ cc.enabled=false; D.transform.position=new Vector3(4,-17,z); cc.enabled=true; D.State.TrimNeutral(17); p.yaw=-90; await Hold(new[]{Key.W},22); sb.AppendLine(L("contre le mur")); p.yaw=0; await Hold(new[]{Key.Space},3); await Hold(new Key[0],30); sb.AppendLine(L("gilet gonfle, 30 s apres")); if(!D.Active){ await Hold(new[]{Key.R},.5f); await Hold(new Key[0],1);} else D.ResetDive(); } Time.timeScale=1; return sb.ToString(); }
  static string L(string n){ var d=D; return $"{n,-34} t={d.DiveSeconds,5:0}s prof={d.Depth,5:0.0} m  vit={d.AscentRate,6:0.0} m/min  gilet={d.State.BcdLitres(d.Depth):0.0} L  bar={d.State.TankBar:0.0}  pos={d.head.position}  actif={d.Active}"; }
  public static async Task<string> Run(){ if(Keyboard.current==null) InputSystem.AddDevice<Keyboard>(); InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; Application.runInBackground=true; Time.timeScale=4; var sb=new StringBuilder(); var p=Object.FindFirstObjectByType<DesktopPreview>(); p.yaw=0;p.pitch=0;
    sb.AppendLine(L("depart")); await Hold(new Key[0],10); sb.AppendLine(L("10 s sans rien toucher"));
    await Hold(new[]{Key.C},2); sb.AppendLine(L("purge 2 s")); await Hold(new Key[0],25); sb.AppendLine(L("descente 25 s")); await Hold(new Key[0],30); sb.AppendLine(L("descente 30 s de plus"));
    for(int i=0;i<40 && D.AscentRate< -1f;i++) await Hold(new[]{Key.Space},.3f); sb.AppendLine(L("gonfle pour stabiliser"));
    var a=D.head.position; await Hold(new[]{Key.W},10); sb.AppendLine(L($"palmage 10 s ({Vector3.Distance(a,D.head.position):0.0} m)"));
    p.yaw=-90; await Hold(new[]{Key.W},25); sb.AppendLine(L($"contre le tombant (x mur={WX(D.head.position.z):0.0})"));
    p.yaw=0; await Hold(new[]{Key.Space},5); sb.AppendLine(L("gonfle 5 s")); await Hold(new Key[0],40); sb.AppendLine(L("remontee 40 s"));await Hold(new Key[0],25); sb.AppendLine(L("surface"));
    Time.timeScale=1; return sb.ToString(); }
  static float WX(float z){ var h=Physics.Raycast(new Vector3(20,D.head.position.y,z),Vector3.left,out var r,60); return h?r.point.x:999; }
  public static async Task<string> End(){ await Hold(new[]{Key.R},.3f); await Hold(new Key[0],1); var sb=new StringBuilder(L("recommencer")+"\n"); D.State.Breathe(16*60*200,0,60); Time.timeScale=4; await Hold(new Key[0],5); sb.AppendLine(L("bouteille vide")); await Hold(new Key[0],24); sb.AppendLine(L("fin panne d'air")); await Hold(new[]{Key.R},.5f); await Hold(new Key[0],3); Time.timeScale=1; sb.AppendLine(L("nouvelle plongee")); return sb.ToString(); }
}
