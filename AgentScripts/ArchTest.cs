using System.Text; using System.Threading.Tasks; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel; using PlongeeVR;
// Place le plongeur devant l'arche, prend une vue, puis le fait palmer à travers le tunnel.
public static class ArchTest {
  static DiverController D=>Object.FindFirstObjectByType<DiverController>();
  static async Task Hold(Key[] keys,float seconds){ float end=Time.time+seconds; while(Time.time<end){ InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(keys)); await Task.Yield(); } InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState()); await Task.Yield(); }
  public static async Task<string> Place(float z,float yaw,float pitch){ var d=D; var g=GameObject.Find("Arche"); var b=g.GetComponent<Renderer>().bounds; var c=b.center;
    var cc=d.GetComponent<CharacterController>(); cc.enabled=false; var off=d.transform.position-d.head.position; d.transform.position=new Vector3(c.x,b.min.y+1.5f,z)+off; cc.enabled=true;
    await Task.Delay(200); d.State.TrimNeutral(d.Depth); var p=Object.FindFirstObjectByType<DesktopPreview>(); p.yaw=yaw; p.pitch=pitch; await Task.Delay(300);
    return $"tete={d.head.position} arche centre x={c.x:0.0} z {b.min.z:0.0}..{b.max.z:0.0} bas={b.min.y:0.0} haut={b.max.y:0.0}"; }
  public static async Task<string> Traverse(){ if(Keyboard.current==null) InputSystem.AddDevice<Keyboard>(); InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; Application.runInBackground=true;
    var sb=new StringBuilder(); var d=D; Time.timeScale=2; float minY=99,maxY=-99; float t0=Time.time;
    while(Time.time-t0<40 && d.head.position.z<26f){ InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.W)); await Task.Yield(); if(d.head.position.z>17.5f&&d.head.position.z<23f){ minY=Mathf.Min(minY,d.head.position.y); maxY=Mathf.Max(maxY,d.head.position.y);} }
    InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState()); Time.timeScale=1;
    return $"arrivee tete={d.head.position} en {Time.time-t0:0.0} s de jeu ; dans le tunnel y entre {minY:0.00} et {maxY:0.00} ; traverse={(d.head.position.z>=26f)}"; } }
