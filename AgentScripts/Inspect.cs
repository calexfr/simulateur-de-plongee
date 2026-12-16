using System.Linq; using System.Text; using UnityEditor; using UnityEngine;
using UnityEngine.XR.OpenXR; using UnityEditor.XR.Management; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;
public static class Inspect {
  public static string All() {
    var sb = new StringBuilder();
    foreach (var g in new[]{BuildTargetGroup.Android, BuildTargetGroup.Standalone}) {
      var s = OpenXRSettings.GetSettingsForBuildTargetGroup(g);
      sb.AppendLine($"== {g} renderMode={s?.renderMode} depth={s?.depthSubmissionMode}");
      if (s!=null) foreach (var f in s.GetFeatures()) if (f.enabled) sb.AppendLine("  on: "+f.name+" | "+f.GetType().Name);
      if (s!=null && g==BuildTargetGroup.Android) foreach (var f in s.GetFeatures()) if (!f.enabled) sb.AppendLine("  off: "+f.name);
      var gs = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(g);
      sb.AppendLine("  loaders: "+(gs?.Manager==null?"none":string.Join(",",gs.Manager.activeLoaders.Select(l=>l.name))) + " init=" + gs?.InitManagerOnStart);
    }
    for (int i=0;i<QualitySettings.names.Length;i++) { var rp = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
      sb.AppendLine($"Q{i} {QualitySettings.names[i]} rp={rp?.name} msaa={rp?.msaaSampleCount} hdr={rp?.supportsHDR} scale={rp?.renderScale} opaqueTex={rp?.supportsCameraOpaqueTexture} depthTex={rp?.supportsCameraDepthTexture} shadowDist={rp?.shadowDistance}"); }
    sb.AppendLine("default rp="+GraphicsSettings.defaultRenderPipeline?.name+" quality="+QualitySettings.GetQualityLevel());
    sb.AppendLine("gfx android="+string.Join(",",PlayerSettings.GetGraphicsAPIs(BuildTarget.Android))+" auto="+PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android));
    return sb.ToString();
  }
}
