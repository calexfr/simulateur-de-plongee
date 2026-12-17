using System.Threading.Tasks; using UnityEngine; using PlongeeVR;
// Départ sans rien toucher : profondeur toutes les 15 s pendant 90 s, pour un réglage de gilet donné.
public static class TrimTest { public static async Task<string> Run(float trimKg){ var d=Object.FindFirstObjectByType<DiverController>(); d.startTrimKg=trimKg; d.ResetDive(); Time.timeScale=3; string s=$"reglage {trimKg:+0.00;-0.00} kg :"; float t0=d.DiveSeconds, next=0;
  while(d.DiveSeconds-t0<90f){ if(d.DiveSeconds-t0>=next){ s+=$" {next:0}s={d.Depth:0.00}"; next+=15; } await Task.Yield(); } Time.timeScale=1; return s+$" 90s={d.Depth:0.00}"; } }
