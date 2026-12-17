using System.Threading.Tasks; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using PlongeeVR;
// Vues et traversée de la cheminée : entrée sur le plateau (x≈-19, z=-55), sortie sur le tombant (x≈-6.5, y=-17.6).
public static class ChimTest {
  static DiverController D=>Object.FindFirstObjectByType<DiverController>();
  public static async Task<string> Place(float x,float y,float z,float yaw,float pitch,bool lamp){ var d=D; var cc=d.GetComponent<CharacterController>(); var off=d.transform.position-d.head.position; cc.enabled=false; d.transform.position=new Vector3(x,y,z)+off; cc.enabled=true;
    typeof(DiverController).GetProperty("HoldingStart").SetValue(d,false); await Task.Delay(200); d.State.TrimNeutral(d.Depth); var p=Object.FindFirstObjectByType<DesktopPreview>(); p.yaw=yaw-d.transform.eulerAngles.y; p.pitch=pitch; // cap dans le monde
    if(d.LampOn!=lamp) typeof(DiverController).GetProperty("LampOn").SetValue(d,lamp); await Task.Delay(300); return $"tete={d.head.position} lampe={d.LampOn}"; }
  public static async Task<string> Traverse(){ if(Keyboard.current==null) InputSystem.AddDevice<Keyboard>(); InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; Application.runInBackground=true;
    var d=D; var p=Object.FindFirstObjectByType<DesktopPreview>(); Time.timeScale=2; float t0=Time.time; string log="";
    p.yaw=90; p.pitch=85; while(Time.time-t0<60&&d.head.position.y>-16.6f){ InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.W)); await Task.Yield(); }
    log+=$"descente : tete={d.head.position} a {Time.time-t0:0}s ; "; p.pitch=8;
    float t1=Time.time; while(Time.time-t1<60&&d.head.position.x<-3.5f){ InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.W)); await Task.Yield(); }
    InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState()); Time.timeScale=1;
    return log+$"sortie : tete={d.head.position} a {Time.time-t0:0}s ; sorti={(d.head.position.x>=-3.5f)}"; } }
