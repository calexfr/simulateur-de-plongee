using System.Text; using UnityEngine; using PlongeeVR;
// Où est le creux de la main droite ? Positions des articulations du gant, dans le repère de la main (manette).
public static class GripCheck { public static string Run(){ var d=Object.FindFirstObjectByType<DiverController>(); var hand=d.rightHand; var sb=new StringBuilder();
  foreach(var t in hand.GetComponentsInChildren<Transform>()){ string n=t.name; if(!(n.Contains("Thumb")||n.Contains("Index")||n.Contains("Middle")||n.Contains("Little")||n.Contains("Palm")||n.Contains("Wrist"))) continue; var p=hand.InverseTransformPoint(t.position); sb.Append($"{n,-28} {p.x,7:0.000} {p.y,7:0.000} {p.z,7:0.000}\n"); }
  var torch=hand.Find("Lampe de plongée"); if(torch!=null) sb.Append($"lampe locale {torch.localPosition} rot {torch.localEulerAngles}\n"); return sb.ToString(); } }
