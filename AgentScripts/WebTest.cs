using System.Text; using System.Threading.Tasks; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using PlongeeVR;
// Fait plonger le personnage dans l'éditeur pour vérifier la page de suivi.
public static class WebTest {
  static DiverController D=>Object.FindFirstObjectByType<DiverController>();
  static async Task Hold(Key[] keys,float seconds){ float end=Time.time+seconds; while(Time.time<end){ InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(keys)); await Task.Yield(); } InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState()); await Task.Yield(); }
  static string L(string n)=>$"{n,-22} t={D.DiveSeconds,4:0}s prof={D.Depth,5:0.0} gilet={D.State.BcdLitres(D.Depth):0.0} L x={D.head.position.x:0.0}";
  public static async Task<string> Run(){ if(Keyboard.current==null) InputSystem.AddDevice<Keyboard>(); InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; Application.runInBackground=true; Time.timeScale=2; var sb=new StringBuilder(); var p=Object.FindFirstObjectByType<DesktopPreview>(); p.yaw=0; p.pitch=0;
    sb.AppendLine(L("depart"));
    await Hold(new[]{Key.L},.2f);
    await Hold(new[]{Key.C,Key.LeftShift},3); sb.AppendLine(L("purge inflateur leve"));
    await Hold(new Key[0],20); sb.AppendLine(L("descente"));
    for(int i=0;i<40 && D.AscentRate< -1f;i++) await Hold(new[]{Key.Space},.3f); sb.AppendLine(L("stabilise"));
    p.yaw=-90; p.pitch=-10; await Hold(new[]{Key.W},12); sb.AppendLine(L("palme vers le tombant"));
    Time.timeScale=1; return sb.ToString(); } }
