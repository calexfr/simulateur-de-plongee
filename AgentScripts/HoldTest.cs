using System.Threading.Tasks; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using PlongeeVR;
// Départ : 90 s sans rien toucher (doit rester à 3 m), puis quelques secondes de palmage (la tenue doit s'arrêter).
public static class HoldTest { public static async Task<string> Run(){ if(Keyboard.current==null) InputSystem.AddDevice<Keyboard>(); InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; Application.runInBackground=true;
  var d=Object.FindFirstObjectByType<DiverController>(); d.ResetDive(); Time.timeScale=3; string s="sans rien toucher :"; float t0=d.DiveSeconds, next=0, lo=99, hi=-99;
  while(d.DiveSeconds-t0<90f){ lo=Mathf.Min(lo,d.Depth); hi=Mathf.Max(hi,d.Depth); if(d.DiveSeconds-t0>=next){ s+=$" {next:0}s={d.Depth:0.00}"; next+=15; } await Task.Yield(); }
  s+=$" | entre {lo:0.00} et {hi:0.00} m, tenu={d.HoldingStart}";
  float t1=Time.time; while(Time.time-t1<3f){ InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.W)); await Task.Yield(); } InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState()); await Task.Yield();
  Time.timeScale=1; return s+$" | apres 3 s de palmage : tenu={d.HoldingStart} prof={d.Depth:0.00}"; } }
