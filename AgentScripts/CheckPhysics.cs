using System.Text; using PlongeeVR;
public static class CheckPhysics { public static string Run() {
  var sb=new StringBuilder();
  foreach (var d in new[]{10,12,18,20,30,40}) sb.AppendLine($"sans palier {d} m : {new DecoModel().NoStopMinutes(1+d/10.0):0.0} min");
  var m=new DecoModel(); for(int i=0;i<40*60;i++) m.Step(4,1/60.0); sb.AppendLine($"40 min a 30 m -> palier {m.StopDepth()} m, NDL {m.NoStopMinutes(4)}");
  var k=new DecoModel(); for(int i=0;i<10*60;i++) k.Step(4,1/60.0); sb.AppendLine($"10 min a 30 m -> palier {k.StopDepth()} m, NDL {k.NoStopMinutes(4):0.0}");
  foreach (var d in new[]{2,10,20,30}) { var s=new DiverState(); s.TrimNeutral(d); float b=s.BcdLitres(d);
    sb.AppendLine($"{d} m: gilet neutre {b:0.0} L, net {s.NetBuoyancyKg(d,0):0.00} kg, +3 m plus haut {s.NetBuoyancyKg(d-3<0?0:d-3,0):+0.00;-0.00} kg, +3 m plus bas {s.NetBuoyancyKg(d+3,0):+0.00;-0.00} kg"); }
  foreach (var d in new[]{0,10,30}) { var s=new DiverState(); float t=0; while(s.TankBar>50){s.Breathe(16,d,10);t+=10;} sb.AppendLine($"200->50 bar a {d} m : {t/60:0} min"); }
  return sb.ToString(); } }
