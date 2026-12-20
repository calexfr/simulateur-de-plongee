using System; using System.Collections.Generic; using System.IO; using System.Linq;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;
using UnityEngine.InputSystem; using UnityEngine.InputSystem.XR; using Unity.XR.CoreUtils; using TMPro; using PlongeeVR;

public class MD {
  public List<Vector3> v=new(); public List<Vector3> n=new(); public List<Color> c=new(); public List<int> t=new();
  public int Add(Vector3 p, Vector3 nn, Color col){ v.Add(p); n.Add(nn); c.Add(col); return v.Count-1; }
  public void Tri(int a,int b,int d){ t.Add(a); t.Add(b); t.Add(d); }
  public void Append(MD m, Matrix4x4 x, Color tint){ int o=v.Count; var ni=x.inverse.transpose;
    for(int i=0;i<m.v.Count;i++){ v.Add(x.MultiplyPoint3x4(m.v[i])); n.Add(ni.MultiplyVector(m.n[i]).normalized); var k=m.c[i]; v_c(k,tint); }
    foreach(var i in m.t) t.Add(i+o); }
  void v_c(Color k, Color tint){ c.Add(new Color(k.r*tint.r,k.g*tint.g,k.b*tint.b,k.a)); }
  public MD Smooth(){ for(int i=0;i<n.Count;i++) n[i]=Vector3.zero;
    for(int i=0;i<t.Count;i+=3){ var a=v[t[i]]; var f=Vector3.Cross(v[t[i+1]]-a,v[t[i+2]]-a); n[t[i]]+=f; n[t[i+1]]+=f; n[t[i+2]]+=f; }
    for(int i=0;i<n.Count;i++) n[i]=n[i].normalized; return this; }
  // Oriente chaque face du cote de ses normales.
  void FixWinding(){ for(int i=0;i<t.Count;i+=3){ var f=Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]); if(Vector3.Dot(f,n[t[i]]+n[t[i+1]]+n[t[i+2]])<0){ int q=t[i+1]; t[i+1]=t[i+2]; t[i+2]=q; } } }
  public Mesh ToMesh(string name){ FixWinding(); var m=new Mesh{name=name}; if(v.Count>65000) m.indexFormat=IndexFormat.UInt32; m.SetVertices(v); m.SetNormals(n); m.SetColors(c.Select(k=>(Color32)k).ToList()); m.SetTriangles(t,0); m.RecalculateBounds(); return m; }
  public void Tube(IList<Vector3> path, Func<float,float> radius, int sides, Func<float,Color> col, bool cap=true){
    int start=v.Count; Vector3 refUp=Vector3.up;
    for(int i=0;i<path.Count;i++){ float u=i/(float)(path.Count-1); var d=(path[Mathf.Min(i+1,path.Count-1)]-path[Mathf.Max(i-1,0)]).normalized;
      var s=Vector3.Cross(d, Mathf.Abs(d.y)>.9f?Vector3.right:refUp).normalized; var b=Vector3.Cross(s,d);
      for(int k=0;k<sides;k++){ float a=k*Mathf.PI*2/sides; var nn=s*Mathf.Cos(a)+b*Mathf.Sin(a); Add(path[i]+nn*radius(u),nn,col(u)); } }
    for(int i=0;i<path.Count-1;i++) for(int k=0;k<sides;k++){ int a=start+i*sides+k,b=start+i*sides+(k+1)%sides; Tri(a,b,a+sides); Tri(b,b+sides,a+sides); }
    if(cap){ var d=(path[path.Count-1]-path[path.Count-2]).normalized; int e=Add(path[path.Count-1]+d*radius(1)*.6f,d,col(1)); int l=start+(path.Count-1)*sides; for(int k=0;k<sides;k++) Tri(l+k,l+(k+1)%sides,e); } }
  public void Box(Vector3 ctr, Vector3 h, Color col){ Vector3[] ax={Vector3.right,Vector3.up,Vector3.forward};
    for(int a=0;a<3;a++) for(int s=-1;s<=1;s+=2){ var nn=ax[a]*s; var u=ax[(a+1)%3]; var w=ax[(a+2)%3]; var o=ctr+Vector3.Scale(nn,h); var uu=Vector3.Scale(u,h); var ww=Vector3.Scale(w,h);
      int i=Add(o-uu-ww,nn,col); Add(o+uu-ww,nn,col); Add(o+uu+ww,nn,col); Add(o-uu+ww,nn,col); if(s>0){Tri(i,i+1,i+2);Tri(i,i+2,i+3);} else {Tri(i,i+2,i+1);Tri(i,i+3,i+2);} } }
}

public static class BuildWorld {
  const string Root="Assets/Plongee"; const string Gen=Root+"/Generated";
  const int DecorLayer=30;
  static System.Random rnd=new(7); static float R(float a=0,float b=1)=>a+(b-a)*(float)rnd.NextDouble();
  static float P(float x,float y)=>Mathf.PerlinNoise(x+531.7f,y+217.3f);
  static float N3(Vector3 p)=>(P(p.x,p.y)+P(p.y+31,p.z+7)+P(p.z+83,p.x+19))/3f;
  public static readonly Vector2 WreckXZ=new(17,50);
  // Départ sur le plateau, au bord du tombant, face à la bouée du mouillage (en x = 0, z = 0) :
  // en avançant vers la ligne, le plongeur passe le bord et découvre le tombant.
  // 2,5 m en retrait du bord : un plongeur qui ne fait rien se pose à plat sur le plateau, sans glisser dans le vide.
  public static readonly Vector2 StartXZ=new(-8.97f,5.72f);
  const float StartDepth=3f; // en pleine eau ; le gilet est réglé en équilibre à cette profondeur (DiverController.ResetDive)
  // Tombant : longue falaise le long de z, a gauche du mouillage. Plateau a ~5 m, fond a ~20 m.
  public static float WallX(float z)=>-8f+3.4f*Mathf.Sin(z*.045f)+1.8f*Mathf.Sin(z*.11f+1f)+(P(z*.07f,5)-.5f)*3f;
  public static float H(float x,float z){
    float w=WallX(z), n=(P(x*.06f,z*.06f)-.5f)*1.5f+(P(x*.17f,z*.17f)-.5f)*.5f;
    float flat=Mathf.Clamp01(1-Vector2.Distance(new Vector2(x,z),WreckXZ)/14f);
    float bottom=-20f-.035f*Mathf.Max(0,x-6)+1.7f*Mathf.Exp(-Mathf.Max(0,x-w)*.32f)+n*(1-flat*.8f);
    float plateau=-5.2f+n*.75f;
    return Mathf.Lerp(plateau,bottom,Mathf.SmoothStep(0,1,Mathf.InverseLerp(w-6f,w-4f,x)));
  }
  const int WallRows=36, WallFace=27;
  static Vector3 WallPoint(float z,float row){
    float w=WallX(z); float f=Mathf.Clamp01(row/WallFace), lip=Mathf.Clamp01((row-WallFace)/(WallRows-WallFace));
    float y=Mathf.Lerp(-21.8f,-6.1f,f), x=w+1.5f*(1-f)*(1-f);
    var q=new Vector3(z*.16f,y*.2f,3f); float d=(N3(q)-.5f)*5.2f+(N3(q*3.1f+Vector3.one*4)-.5f)*1.7f+(N3(q*9f)-.5f)*.55f+.38f*Mathf.Sin(y*1.75f+N3(q*.7f)*9f);
    d=Mathf.Max(d,-2.3f);
    if(lip<=0) return new Vector3(x+d,y,z);
    float lx=Mathf.Lerp(w+d,w-8f,lip); float top=-5.2f+.35f*Mathf.Sin(lip*Mathf.PI)+(N3(new Vector3(lx*.5f,2,z*.5f))-.5f)*.9f;
    return new Vector3(lx,lip>.99f?-6.4f:Mathf.Lerp(y,top,Mathf.Sqrt(Mathf.Sin(Mathf.Min(lip*2.2f,1)*Mathf.PI/2))),z);
  }
  // ---------- arche : tunnel de 5,5 m au pied du tombant, parallèle à la paroi, entre le mouillage et l'épave ----------
  public const float ArchZ0=17.5f, ArchLen=5.5f, ArchInnerW=2.7f, ArchInnerH=3.0f, ArchThick=1.4f;
  public static float ArchCX, ArchBase;
  // Le tunnel longe le pied du tombant : on le place juste devant la roche la plus avancée de la paroi.
  static void PlaceArch(){ float maxX=-99, low=99;
    for(float z=ArchZ0-1;z<=ArchZ0+ArchLen+1;z+=.35f) for(int r=0;r<=11;r++) maxX=Mathf.Max(maxX,WallPoint(z,r).x);
    ArchCX=maxX+.35f+(ArchInnerW/2+.15f);
    for(float z=ArchZ0;z<=ArchZ0+ArchLen;z+=.5f) foreach(float dx in new[]{-ArchInnerW/2-.8f,0f,ArchInnerW/2+.8f}) low=Mathf.Min(low,H(ArchCX+dx,z));
    ArchBase=low-.45f; }
  public static bool InArch(float x,float z)=>z>ArchZ0-2.5f&&z<ArchZ0+ArchLen+2.5f&&x>ArchCX-ArchInnerW/2-ArchThick-3f&&x<ArchCX+ArchInnerW/2+ArchThick+2f;
  static float ArchInnerHalfW(int k)=>ArchInnerW/2+.15f*Mathf.Sin(k*.7f);
  static float ArchInnerHeight(int k)=>ArchInnerH+.2f*Mathf.Sin(k*.5f+1);
  const int ArchK=24, ArchJ=20;
  static MD ArchMesh(){ var m=new MD(); var inr=new Vector3[ArchK+1,ArchJ+1]; var outr=new Vector3[ArchK+1,ArchJ+1];
    for(int k=0;k<=ArchK;k++){ float z=ArchZ0+ArchLen*k/ArchK, wi=ArchInnerHalfW(k), hi=ArchInnerHeight(k); bool end=k==0||k==ArchK; float side=k==0?-1:1;
      for(int j=0;j<=ArchJ;j++){ float th=Mathf.PI*j/ArchJ; var dir=new Vector3(Mathf.Cos(th),Mathf.Sin(th),0);
        // voûte intérieure : la roche ne peut que reculer, le passage garde toujours sa taille
        var pi=new Vector3(ArchCX+dir.x*wi,ArchBase+dir.y*hi,z); pi+=dir*(N3(pi*1.3f)*.3f);
        // voûte extérieure : épaisseur et bosses irrégulières ; plus épaisse côté tombant pour s'y fondre,
        // et amincie aux deux entrées pour former un bord arrondi plutôt qu'une face plate
        float wallSide=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.9f,2.9f,th));
        float rim=Mathf.Lerp(.3f,1f,Mathf.SmoothStep(0,1,Mathf.Min(k,ArchK-k)/3.5f));
        float t=ArchThick*(1+.3f*Mathf.Sin(th*3+k*.4f)+1.1f*wallSide)*rim;
        var po=new Vector3(ArchCX+dir.x*(wi+t),ArchBase+dir.y*(hi+t*(.85f+.4f*N3(pi*.4f))),z);
        po+=dir*(((N3(po*.45f)-.5f)*1.7f+(N3(po*1.1f)-.5f)*.7f+(N3(po*2.6f)-.5f)*.3f)*rim);
        if(end){ po.z+=side*Mathf.Max(0,N3(po*.9f)-.25f)*.9f; pi.z+=side*N3(pi*1.7f)*.15f; }
        inr[k,j]=pi; outr[k,j]=po; } }
    Color Rock(Vector3 p,float shade,float light=1f)=>CaveRock(p,shade,light);
    void Strip(Vector3[,] g,bool inner){ int b0=m.v.Count;
      for(int k=0;k<=ArchK;k++) for(int j=0;j<=ArchJ;j++){ var p=g[k,j];
        var dz=g[Mathf.Min(k+1,ArchK),j]-g[Mathf.Max(k-1,0),j]; var dt=g[k,Mathf.Min(j+1,ArchJ)]-g[k,Mathf.Max(j-1,0)];
        var rad=new Vector3(p.x-ArchCX,p.y-ArchBase,0).normalized; var nn=Vector3.Cross(dz,dt).normalized; if(Vector3.Dot(nn,rad)<0) nn=-nn; if(inner) nn=-nn;
        // intérieur sombre au milieu du tunnel, plus clair vers les entrées
        float e=Mathf.Min(k,ArchK-k)/(ArchK*.5f); float sh=inner?.9f:Mathf.Lerp(.7f,1.05f,Mathf.InverseLerp(-.5f,.7f,nn.y));
        float light=inner?Mathf.Lerp(.75f,.16f,Mathf.Sqrt(e))*Mathf.Lerp(1f,.75f,Mathf.Sin(Mathf.PI*j/ArchJ)):1f;
        m.Add(p,nn,Rock(p,sh,light)); }
      for(int k=0;k<ArchK;k++) for(int j=0;j<ArchJ;j++){ int a=b0+k*(ArchJ+1)+j,c=a+ArchJ+1; m.Tri(a,c,a+1); m.Tri(a+1,c,c+1); } }
    Strip(inr,true); Strip(outr,false);
    foreach(int k in new[]{0,ArchK}){ int b0=m.v.Count; var nn=new Vector3(0,.25f,k==0?-1:1).normalized;
      for(int j=0;j<=ArchJ;j++){ m.Add(inr[k,j],nn,Rock(inr[k,j],.85f,.7f)); m.Add(outr[k,j],nn,Rock(outr[k,j],.85f,.9f)); }
      for(int j=0;j<ArchJ;j++){ int a=b0+j*2; m.Tri(a,a+1,a+2); m.Tri(a+1,a+3,a+2); } }
    return m; }
  /// <summary>Roche de grotte : couleur du tombant ; l'alpha dit quelle part de la lumière du jour arrive (matériau avec _Occlusion).</summary>
  static Color CaveRock(Vector3 p,float shade,float light){ float a=N3(p*.5f),b=N3(p*1.9f+Vector3.one*3); var c=Color.Lerp(new Color(.34f,.30f,.27f),new Color(.54f,.47f,.38f),b); if(a>.55f) c=Color.Lerp(c,new Color(.60f,.26f,.32f),.5f); else if(a<.42f) c=Color.Lerp(c,new Color(.62f,.44f,.18f),.4f); c*=shade; c.a=Mathf.Clamp01(light); return c; }

  // ---------- cheminée : un trou dans le plateau qui descend et ressort sur le tombant ----------
  // De l'autre côté du mouillage par rapport à l'épave (l'épave est à z = +50).
  public const float ChimZ=-55f, ChimR=1.8f, ChimExitY=-17.6f;
  public static Vector3 ChimTop, ChimExit; public static readonly List<Vector3> ChimPath=new();
  static float RowAt(float y)=>Mathf.Clamp((y+21.8f)/15.7f*WallFace,0,WallFace);
  /// <summary>Le tombant à cette hauteur et à cet endroit (x de sa surface).</summary>
  static float WallFaceX(float y,float z)=>WallPoint(z,RowAt(y)).x;
  static void PlaceChimney(){ float w=WallX(ChimZ); float xe=w-10.5f; float top=H(xe,ChimZ)-.3f;
    // la sortie doit déboucher devant la roche la plus avancée autour du trou
    float fmax=-99; for(float dz=-3f;dz<=3f;dz+=.35f) for(float y=ChimExitY-3f;y<=ChimExitY+3f;y+=.3f) fmax=Mathf.Max(fmax,WallFaceX(y,ChimZ+dz));
    var p0=new Vector2(xe,top); var p1=new Vector2(xe,ChimExitY+3.5f); var p2=new Vector2(xe+3.5f,ChimExitY); var p3=new Vector2(fmax+.4f,ChimExitY);
    ChimPath.Clear(); const int n=48; for(int i=0;i<=n;i++){ float u=i/(float)n, v=1-u; var q=v*v*v*p0+3*v*v*u*p1+3*v*u*u*p2+u*u*u*p3; ChimPath.Add(new Vector3(q.x,q.y,ChimZ)); }
    ChimTop=ChimPath[0]; ChimExit=ChimPath[n]; }
  /// <summary>Lumière du jour dans la cheminée : vient du trou du plateau, presque nulle au-delà de 15 m, lueur bleue près de la sortie.</summary>
  public static float ChimLight(int k){ var c=ChimPath[k]; float fromTop=Mathf.Clamp01(1f-(ChimTop.y-c.y)/7f); float deep=Mathf.InverseLerp(-15f,-9f,c.y); float exit=Mathf.Clamp01(1f-Vector3.Distance(c,ChimExit)/3.5f);
    return Mathf.Max(.02f,Mathf.Max(fromTop*fromTop*.9f*Mathf.Lerp(.25f,1f,deep),exit*exit*.55f)); }
  /// <summary>Point du conduit le plus proche (indice) et sa distance.</summary>
  static int ChimNearest(Vector3 p,out float dist){ dist=99; int best=0; for(int i=0;i<ChimPath.Count-1;i++){ var a=ChimPath[i]; var ab=ChimPath[i+1]-a; float t=Mathf.Clamp01(Vector3.Dot(p-a,ab)/ab.sqrMagnitude); float d=Vector3.Distance(p,a+ab*t); if(d<dist){ dist=d; best=t<.5f?i:i+1; } } return best; }
  /// <summary>Part de la lumière du jour sur le sable : sombre sous l'arche et dans l'embouchure de la cheminée.</summary>
  static float TerrainDaylight(float x,float y,float z){ float l=Mathf.Lerp(.22f,1f,Mathf.InverseLerp(.38f,1f,ArchShade(x,z)));
    if(Mathf.Abs(z-ChimZ)<ChimCut+3f){ int k=ChimNearest(new Vector3(x,y,z),out float d); l=Mathf.Min(l,Mathf.Lerp(ChimLight(k),1f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(ChimR,ChimCut+1.2f,d)))); }
    return l; }
  public static float ChimDistance(Vector3 p){ float best=99; for(int i=0;i<ChimPath.Count-1;i++){ var a=ChimPath[i]; var ab=ChimPath[i+1]-a; float t=Mathf.Clamp01(Vector3.Dot(p-a,ab)/ab.sqrMagnitude); best=Mathf.Min(best,Vector3.Distance(p,a+ab*t)); } return best; }
  public static bool InChimney(float x,float z)=>new Vector2(x-ChimTop.x,z-ChimZ).magnitude<6.2f||(Mathf.Abs(z-ChimZ)<5.5f&&x>ChimExit.x-6f&&x<ChimExit.x+4.5f);
  // Rayon maximal de la paroi du conduit (rayon + ondulation + bosses), plus une marge.
  const float ChimCut=ChimR+.15f+.57f+.25f;
  /// <summary>
  /// Retire les triangles qui entrent dans la cheminée : on teste les sommets, le centre et le milieu des côtés,
  /// pour qu'aucun bout de paroi ou de sable ne dépasse dans le conduit.
  /// Le sable n'est percé que derrière la paroi (pente cachée sous la falaise) et pour le trou du plateau, jamais devant la sortie.
  /// </summary>
  static void CutChimney(MD m,bool terrain){ var keep=new List<int>(m.t.Count); var pts=new Vector3[7];
    for(int i=0;i<m.t.Count;i+=3){ Vector3 a=m.v[m.t[i]],b=m.v[m.t[i+1]],d=m.v[m.t[i+2]]; var c=(a+b+d)/3f; bool cut=false;
      if(Mathf.Abs(c.z-ChimZ)<ChimCut+2.5f&&(!terrain||c.x<WallFaceX(c.y,c.z)-.4f)){
        pts[0]=a; pts[1]=b; pts[2]=d; pts[3]=c; pts[4]=(a+b)/2; pts[5]=(b+d)/2; pts[6]=(d+a)/2;
        foreach(var p in pts) if(ChimDistance(p)<ChimCut){ cut=true; break; } }
      if(terrain&&new Vector2(c.x-ChimTop.x,c.z-ChimZ).magnitude<3.3f&&c.y>ChimTop.y-2f) cut=true;
      if(!cut){ keep.Add(m.t[i]); keep.Add(m.t[i+1]); keep.Add(m.t[i+2]); } }
    m.t.Clear(); m.t.AddRange(keep); }
  const int ChimJ=26;
  static MD ChimMesh(){ var m=new MD(); int K=ChimPath.Count-1; var g=new Vector3[K+1,ChimJ+1]; var sandy=new float[K+1,ChimJ+1];
    // Près de la sortie, le plancher du conduit remonte au niveau du sable du pied du tombant : pas de marche au seuil.
    // Calé sur le sable le plus haut de l'embouchure (il remonte contre le pied du tombant) : le plancher le recouvre entièrement.
    float floorY=-99; for(float x=ChimExit.x-2.5f;x<=ChimExit.x+1.5f;x+=.25f) for(float z=ChimZ-2.6f;z<=ChimZ+2.6f;z+=.25f) floorY=Mathf.Max(floorY,H(x,z)); floorY+=.04f;
    for(int k=0;k<=K;k++){ var c=ChimPath[k]; var tan=(ChimPath[Mathf.Min(k+1,K)]-ChimPath[Mathf.Max(k-1,0)]).normalized; var a=Vector3.forward; var b=Vector3.Cross(tan,a).normalized;
      float r=ChimR+.15f*Mathf.Sin(k*.45f);
      float nearExit=Mathf.SmoothStep(0,1,Mathf.Clamp01((1f-Vector3.Distance(c,ChimExit)/5f)*1.8f));
      for(int j=0;j<=ChimJ;j++){ float ph=Mathf.PI*2*j/ChimJ; var dir=a*Mathf.Cos(ph)+b*Mathf.Sin(ph); var p=c+dir*r; p+=dir*(N3(p*1.2f)*.45f+N3(p*3f)*.12f);
        if(nearExit>0&&p.y<floorY){ sandy[k,j]=nearExit; p.y=Mathf.Lerp(p.y,floorY+(N3(p*2f)-.5f)*.08f,nearExit); } g[k,j]=p; } }
    float Light(int k)=>ChimLight(k);
    int b0=m.v.Count;
    for(int k=0;k<=K;k++) for(int j=0;j<=ChimJ;j++){ var p=g[k,j]; var dk=g[Mathf.Min(k+1,K),j]-g[Mathf.Max(k-1,0),j]; var dj=g[k,(j+1)%ChimJ]-g[k,(j+ChimJ-1)%ChimJ];
      var nn=Vector3.Cross(dk,dj).normalized; if(Vector3.Dot(nn,ChimPath[k]-p)<0) nn=-nn;
      var col=CaveRock(p,.95f,Light(k)); if(sandy[k,j]>0){ var sand=Color.Lerp(new Color(.80f,.71f,.53f),new Color(.66f,.60f,.47f),N3(p*.6f)); sand.a=col.a; col=Color.Lerp(col,sand,sandy[k,j]); } m.Add(p,nn,col); }
    for(int k=0;k<K;k++) for(int j=0;j<ChimJ;j++){ int a=b0+k*(ChimJ+1)+j,c=a+ChimJ+1; m.Tri(a,c,a+1); m.Tri(a+1,c,c+1); }
    // bord du trou sur le plateau : de la roche qui recouvre le sable découpé, et se fond dans le sable
    { int r0=m.v.Count; for(int j=0;j<=ChimJ;j++){ var top=g[0,j]; var d=new Vector3(top.x-ChimTop.x,0,top.z-ChimZ).normalized; float ph=Mathf.PI*2*j/ChimJ;
        var mid=ChimTop+d*2.6f; mid.y=H(mid.x,mid.z)+.1f; float ro=5.1f+(N3(new Vector3(ph*2,1,3))-.5f)*.8f; var outp=ChimTop+d*ro; outp.y=H(outp.x,outp.z)+.06f;
        m.Add(top,Vector3.up,CaveRock(top,.9f,.95f)); m.Add(mid,Vector3.up,CaveRock(mid,1f,1f)); var sand=Color.Lerp(new Color(.80f,.71f,.53f),new Color(.55f,.48f,.40f),.4f); sand.a=1; m.Add(outp,Vector3.up,sand); }
      for(int j=0;j<ChimJ;j++){ int a=r0+j*3; for(int q=0;q<2;q++){ m.Tri(a+q,a+3+q,a+q+1); m.Tri(a+q+1,a+3+q,a+4+q); } } }
    // bord de la sortie sur le tombant : un anneau de roche posé sur la paroi
    { int r0=m.v.Count; for(int j=0;j<=ChimJ;j++){ var e=g[K,j]; var d=new Vector3(0,e.y-ChimExit.y,e.z-ChimZ).normalized; float ph=Mathf.PI*2*j/ChimJ; float ro=4.4f+(N3(new Vector3(ph*2,5,1))-.5f)*.8f;
        float y=ChimExit.y+d.y*ro, z=ChimZ+d.z*ro; var outp=new Vector3(WallFaceX(y,z)+.12f,Mathf.Max(y,H(WallFaceX(y,z)+.5f,z)-.3f),z);
        m.Add(e,Vector3.right,CaveRock(e,.9f,.6f)); m.Add(outp,Vector3.right,CaveRock(outp,.95f,1f)); }
      for(int j=0;j<ChimJ;j++){ int a=r0+j*2; m.Tri(a,a+2,a+1); m.Tri(a+1,a+2,a+3); } }
    return m; }

  /// <summary>Le sable sous la voûte reçoit moins de lumière : plus sombre au milieu du tunnel.</summary>
  static float ArchShade(float x,float z){ float across=Mathf.InverseLerp(ArchInnerW/2+1.2f,ArchInnerW/2-.3f,Mathf.Abs(x-ArchCX)); float along=Mathf.InverseLerp(0,1.6f,Mathf.Min(z-ArchZ0,ArchZ0+ArchLen-z)); return Mathf.Lerp(1f,.38f,Mathf.Clamp01(across)*Mathf.Clamp01(along)); }
  /// <summary>Hauteur libre la plus faible au-dessus du sable, dans l'axe du tunnel.</summary>
  public static float ArchClearance(){ float c=99; for(int k=0;k<=ArchK;k++){ float z=ArchZ0+ArchLen*k/ArchK; c=Mathf.Min(c,ArchBase+ArchInnerHeight(k)-H(ArchCX,z)); } return c; }

  static Vector3 NormalAt(float x,float z){ const float e=.6f; return new Vector3(H(x-e,z)-H(x+e,z),2*e,H(x,z-e)-H(x,z+e)).normalized; }

  static List<Mesh> meshes=new();
  static Mesh Save(MD m,string name){ var k=m.ToMesh(name); meshes.Add(k); return k; }

  // ---------- modèles ----------
  static MD Ico(int sub){ float g=(1+Mathf.Sqrt(5))/2; var p=new List<Vector3>{new(-1,g,0),new(1,g,0),new(-1,-g,0),new(1,-g,0),new(0,-1,g),new(0,1,g),new(0,-1,-g),new(0,1,-g),new(g,0,-1),new(g,0,1),new(-g,0,-1),new(-g,0,1)}; p=p.Select(q=>q.normalized).ToList();
    var t=new List<int>{0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1};
    for(int s=0;s<sub;s++){ var cache=new Dictionary<long,int>(); int Mid(int a,int b){ long k=((long)Mathf.Min(a,b)<<32)+Mathf.Max(a,b); if(cache.TryGetValue(k,out var i)) return i; p.Add(((p[a]+p[b])/2).normalized); cache[k]=p.Count-1; return p.Count-1; }
      var q=new List<int>(); for(int i=0;i<t.Count;i+=3){ int a=t[i],b=t[i+1],c=t[i+2],x=Mid(a,b),y=Mid(b,c),z=Mid(c,a); q.AddRange(new[]{a,x,z,b,y,x,c,z,y,x,y,z}); } t=q; }
    var m=new MD(); foreach(var q in p) m.Add(q,q,Color.white); m.t=t; return m; }
  static MD Rock(int sub,float seed,float rough=.55f){ var m=Ico(sub); for(int i=0;i<m.v.Count;i++){ var q=m.v[i]+Vector3.one*seed; float d=1+(N3(q*1.1f)-.5f)*2.2f*rough+(N3(q*2.9f)-.5f)*.7f*rough+(N3(q*7f)-.5f)*.25f*rough; var r=m.v[i]*d; r.y*=.72f; m.v[i]=r;
      float k=N3(q*2.3f); m.c[i]=Color.Lerp(new Color(.30f,.27f,.25f),new Color(.50f,.45f,.38f),k)*Mathf.Lerp(.6f,1.1f,Mathf.InverseLerp(-.6f,.8f,r.y)); if(k>.56f) m.c[i]=Color.Lerp(m.c[i],new Color(.50f,.28f,.38f),.6f); var cc=m.c[i]; cc.a=0; m.c[i]=cc; } return m.Smooth(); }
  static Color A(Color c,float a=0){c.a=a;return c;}
  static MD Branching(int seed){ rnd=new(seed); var m=new MD(); void Grow(Vector3 p,Vector3 d,float len,float r,int depth){ var e=p+d*len; var mid=(p+e)/2+new Vector3(R(-1),R(-.5f),R(-1))*len*.1f; float dd=depth;
        m.Tube(depth==0?new[]{p,e}:new[]{p,mid,e},u=>Mathf.Lerp(r,r*.7f,u),depth==0?4:5,u=>A(Color.Lerp(new Color(.75f,.7f,.62f),Color.white,(3-dd+u)/3f)),depth==0); if(depth==0) return; int k=depth==3?4:R()<.5f?3:2; for(int i=0;i<k;i++){ var nd=(d*.9f+new Vector3(R(-1),R(0,.7f),R(-1))*.95f).normalized; Grow(e,nd,len*R(.65f,.9f),r*.68f,depth-1);} }
      for(int i=0;i<3;i++) Grow(Vector3.down*.05f,new Vector3(R(-.8f),1,R(-.8f)).normalized,.24f,.055f,2); return m; }
  static MD Fan(int seed){ rnd=new(seed); var m=new MD(); void Grow(Vector3 p,float ang,float len,float r,int depth){ var d=new Vector3(Mathf.Sin(ang),Mathf.Cos(ang),0); var e=p+d*len+Vector3.forward*R(-.03f,.03f); m.Tube(new[]{p,e},u=>Mathf.Lerp(r,r*.75f,u),4,u=>A(Color.white,Mathf.Clamp01(e.y)*.06f),depth==0); if(depth==0) return; int k=R()<.45f?3:2; for(int i=0;i<k;i++) Grow(e,ang+Mathf.Lerp(-.52f,.52f,k==1?.5f:i/(float)(k-1))+R(-.12f,.12f),len*R(.74f,.94f),r*.72f,depth-1);} Grow(Vector3.down*.04f,R(-.1f,.1f),.32f,.034f,4); return m; }
  static MD Brain(){ var m=Ico(2); for(int i=0;i<m.v.Count;i++){ var q=m.v[i]; float f=Mathf.Abs(Mathf.Sin(N3(q*2.6f)*26f)); m.v[i]=new Vector3(q.x,q.y*.75f,q.z)*(1+.07f*f); m.c[i]=A(Color.Lerp(new Color(.5f,.5f,.5f),Color.white,f)); } return m.Smooth(); }
  static MD Sponge(int seed){ rnd=new(seed); var m=new MD(); for(int i=0;i<7;i++){ var b=new Vector3(R(-.22f,.22f),-.05f,R(-.22f,.22f)); float h=R(.35f,.95f); var lean=new Vector3(b.x*.9f,h,b.z*.9f); float r=R(.06f,.1f); m.Tube(new[]{b,b+lean*.5f,b+lean,b+lean*1.02f,b+lean*.8f},u=>u<.74f?r*(.8f+u*.5f):u<.9f?r*.72f:r*.5f,6,u=>A(u>.9f?new Color(.12f,.1f,.1f):Color.Lerp(new Color(.6f,.6f,.6f),Color.white,u*1.3f)),false);} return m; }
  static MD Table(int seed){ rnd=new(seed); var m=new MD(); m.Tube(new[]{Vector3.down*.1f,Vector3.up*.28f},u=>Mathf.Lerp(.16f,.1f,u),7,u=>A(new Color(.6f,.55f,.5f)),false); int c=m.Add(Vector3.up*.3f,Vector3.up,Color.white); int s=18; float[] rr=new float[s]; for(int i=0;i<s;i++) rr[i]=R(.75f,1.05f);
      for(int ring=1;ring<=3;ring++) for(int i=0;i<s;i++){ float a=i*Mathf.PI*2/s, r=rr[i]*ring/3f; m.Add(new Vector3(Mathf.Cos(a)*r,.3f+r*r*.1f+R(-.02f,.02f),Mathf.Sin(a)*r),Vector3.up,Color.Lerp(new Color(.8f,.8f,.8f),Color.white,ring/3f)); }
      for(int i=0;i<s;i++){ int j=(i+1)%s; m.Tri(c,c+1+j,c+1+i); for(int ring=0;ring<2;ring++){ int a=c+1+ring*s+i,b=c+1+ring*s+j; m.Tri(a,b,a+s); m.Tri(b,b+s,a+s);} } for(int i=c;i<m.c.Count;i++) m.c[i]=A(m.c[i]); return m.Smooth(); }
  static MD Grass(int seed,int blades,float h,float w){ rnd=new(seed); var m=new MD(); for(int b=0;b<blades;b++){ float a=R(0,6.28f); var o=new Vector3(R(-.3f,.3f),-.05f,R(-.3f,.3f)); var s=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*w; var lean=new Vector3(R(-.22f,.22f),0,R(-.22f,.22f)); float hh=h*R(.6f,1.1f); var nn=Vector3.Lerp(Vector3.Cross(s.normalized,Vector3.up),Vector3.up,.6f).normalized; int st=m.v.Count; 
        for(int k=0;k<=3;k++){ float u=k/3f; var p=o+Vector3.up*hh*u+lean*u*u*hh; var col=A(Color.Lerp(new Color(.45f,.45f,.4f),Color.white,u),u*u*.22f*h); float ww=u>.99f?.25f:1; m.Add(p-s*ww,nn,col); m.Add(p+s*ww,nn,col); if(k<3){ int i=st+k*2; m.Tri(i,i+2,i+1); m.Tri(i+1,i+2,i+3);} } } return m; }
  static MD Fish(Color back,Color belly,Color stripe,float height,int stripes){ var m=new MD(); int seg=6,sides=6; float Prof(float u)=>Mathf.Pow(Mathf.Sin(Mathf.PI*Mathf.Clamp01(Mathf.Pow(u,.72f)*.96f+.02f)),.75f);
      for(int i=0;i<=seg;i++){ float u=i/(float)seg, z=.5f-u*.8f, r=Mathf.Max(.02f,Prof(u)); for(int k=0;k<sides;k++){ float a=k*Mathf.PI*2/sides; var nn=new Vector3(Mathf.Cos(a),Mathf.Sin(a)*.5f,0).normalized; float y=Mathf.Sin(a); var col=Color.Lerp(belly,back,y*.5f+.5f); if(stripes>0 && Mathf.Sin(u*Mathf.PI*2*stripes)>.35f) col=stripe; if(i==1&&Mathf.Abs(y)<.8f&&Mathf.Abs(Mathf.Cos(a))>.6f) col=new Color(.04f,.04f,.05f); m.Add(new Vector3(Mathf.Cos(a)*r*height*.36f,y*r*height*.5f,z),nn,col);} }
      for(int i=0;i<seg;i++) for(int k=0;k<sides;k++){ int a=i*sides+k,b=i*sides+(k+1)%sides; m.Tri(a,a+sides,b); m.Tri(b,a+sides,b+sides);} 
      void Fin(Vector3 a,Vector3 b,Vector3 c2,Vector3 d){ int i=m.Add(a,Vector3.right,back); m.Add(b,Vector3.right,back); m.Add(c2,Vector3.right,stripe); m.Add(d,Vector3.right,stripe); m.Tri(i,i+1,i+2); m.Tri(i,i+2,i+3);} 
      Fin(new(0,0,-.27f),new(0,.02f,-.3f),new(0,height*.45f,-.52f),new(0,.0f,-.42f)); Fin(new(0,0,-.27f),new(0,-.02f,-.3f),new(0,-height*.45f,-.52f),new(0,0,-.42f)); Fin(new(0,height*.42f,.2f),new(0,height*.4f,-.12f),new(0,height*.62f,-.16f),new(0,height*.66f,.05f)); Fin(new(0,-height*.4f,.0f),new(0,-height*.35f,-.15f),new(0,-height*.55f,-.2f),new(0,-height*.52f,-.06f)); return m; }
  static MD Wreck(){ var m=new MD(); int L=26,K=13; float len=19,wid=4.6f,hei=3.4f; Color Rust(Vector3 p){ float k=N3(p*.6f),g=N3(p*1.7f+Vector3.one*9); var c=Color.Lerp(new Color(.30f,.17f,.10f),new Color(.46f,.33f,.22f),k); if(g>.55f) c=Color.Lerp(c,new Color(.28f,.38f,.24f),.65f); return A(c); }
      for(int i=0;i<=L;i++){ float u=i/(float)L, z=(u-.5f)*len; float b=Mathf.Pow(Mathf.Sin(Mathf.PI*Mathf.Clamp(u*.9f+.1f,0,1)),.55f); if(u>.97f) b=.05f; float sheer=1+Mathf.Pow(Mathf.Abs(u-.45f)*1.6f,2)*.35f; for(int k=0;k<=K;k++){ float a=Mathf.PI*k/K; float x=-Mathf.Cos(a)*wid*.5f*b*Mathf.Lerp(1,.9f,Mathf.Sin(a)); float y=hei*(sheer-Mathf.Pow(Mathf.Max(0,Mathf.Sin(a)),.6f)*sheer)+ (N3(new Vector3(x,u*9,a))-.5f)*.12f; var p=new Vector3(x,y,z); m.Add(p,Vector3.up,Rust(p)); } }
      for(int i=0;i<L;i++) for(int k=0;k<K;k++){ if((i==9||i==10)&&(k==3||k==4)) continue; int a=i*(K+1)+k; m.Tri(a,a+1,a+K+1); m.Tri(a+1,a+K+2,a+K+1);} m.Smooth(); 
      void B(Vector3 c,Vector3 h)=>m.Box(c,h,Rust(c));
      for(int i=0;i<9;i++){ float z=-8.2f+i*1.05f; if(i==4||i==5) continue; B(new(0,2.75f,z),new(1.95f,.05f,.5f)); } for(int i=0;i<5;i++) B(new(0,2.8f,3.2f+i*1.1f),new(Mathf.Lerp(1.9f,.6f,i/4f),.05f,.5f));
      foreach(var x in new[]{-1.35f,1.35f}) { B(new(x,3.3f,-5.5f),new(.06f,.5f,1.7f)); B(new(x,5.0f,-5.5f),new(.06f,.25f,1.7f)); foreach(var z in new[]{-7.1f,-5.5f,-3.9f}) B(new(x,4.2f,z),new(.07f,.6f,.12f)); } foreach(var z in new[]{-7.2f,-3.8f}) { B(new(0,3.3f,z),new(1.35f,.5f,.06f)); B(new(0,5.0f,z),new(1.35f,.25f,.06f)); B(new(0,4.2f,z),new(.1f,.6f,.07f)); } B(new(0,5.3f,-5.5f),new(1.6f,.07f,2f));
      m.Tube(new[]{new Vector3(0,2.6f,2.2f),new Vector3(.1f,6f,2.2f),new Vector3(.5f,9.2f,2.5f)},u=>Mathf.Lerp(.15f,.07f,u),8,u=>A(new Color(.36f,.25f,.18f))); m.Tube(new[]{new Vector3(-1.5f,6.6f,2.2f),new Vector3(1.8f,6.9f,2.3f)},u=>.06f,6,u=>A(new Color(.36f,.25f,.18f))); m.Tube(new[]{new Vector3(0,5.3f,-6.3f),new Vector3(0,6.9f,-6.4f)},u=>.42f,12,u=>A(new Color(.33f,.16f,.11f)),false); return m; }

  static Texture2D Tex(string name,Func<int,int,float> f,int size){ var t=new Texture2D(size,size,TextureFormat.RGB24,false); for(int y=0;y<size;y++) for(int x=0;x<size;x++){ float k=Mathf.Clamp01(f(x,y)); t.SetPixel(x,y,new Color(k,k,k)); } string path=$"{Gen}/{name}.png"; File.WriteAllBytes(path,t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); AssetDatabase.ImportAsset(path); var imp=(TextureImporter)AssetImporter.GetAtPath(path); imp.sRGBTexture=false; imp.wrapMode=TextureWrapMode.Repeat; imp.mipmapEnabled=true; imp.anisoLevel=2; imp.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(path); }
  static Texture2D Caustic(){ const int g=7,s=256; var r=new System.Random(3); var pts=new Vector2[g,g]; for(int i=0;i<g;i++)for(int j=0;j<g;j++) pts[i,j]=new((float)r.NextDouble(),(float)r.NextDouble());
    return Tex("Caustiques",(x,y)=>{ float u=x*g/(float)s,v=y*g/(float)s; u+=.28f*Mathf.Sin(2*Mathf.PI*(v/g*2)); v+=.28f*Mathf.Sin(2*Mathf.PI*(x/(float)s*2)); int cx=Mathf.FloorToInt(u),cy=Mathf.FloorToInt(v); float a=9,b=9; for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){ var p=pts[((cx+i)%g+g)%g,((cy+j)%g+g)%g]; float d=Vector2.Distance(new(u,v),new(cx+i+p.x,cy+j+p.y)); if(d<a){b=a;a=d;} else if(d<b) b=d; } return .06f+.94f*Mathf.Pow(Mathf.Clamp01(1-(b-a)*1.25f),3.2f); },s); }
  static Texture2D Grain(){ const int s=256; var r=new System.Random(5); var l=new float[4][,]; int[] f={6,14,34,90}; for(int o=0;o<4;o++){ l[o]=new float[f[o],f[o]]; for(int i=0;i<f[o];i++)for(int j=0;j<f[o];j++) l[o][i,j]=(float)r.NextDouble(); }
    return Tex("Grain",(x,y)=>{ float t=0,w=0,a=1; for(int o=0;o<4;o++){ float u=x*f[o]/(float)s,v=y*f[o]/(float)s; int i=(int)u,j=(int)v; float p=Mathf.SmoothStep(0,1,u-i),q=Mathf.SmoothStep(0,1,v-j); int i2=(i+1)%f[o],j2=(j+1)%f[o]; t+=a*Mathf.Lerp(Mathf.Lerp(l[o][i,j],l[o][i2,j],p),Mathf.Lerp(l[o][i,j2],l[o][i2,j2],p),q); w+=a; a*=.85f;} return (t/w-.5f)*1.7f+.5f; },s); }
  static Material Mat(string name,string shader,Action<Material> set=null){ string p=$"{Gen}/{name}.mat"; var m=AssetDatabase.LoadAssetAtPath<Material>(p); var sh=Shader.Find(shader); if(sh==null) throw new Exception("shader introuvable "+shader); if(m==null){ m=new Material(sh); AssetDatabase.CreateAsset(m,p);} else m.shader=sh; m.enableInstancing=true; set?.Invoke(m); EditorUtility.SetDirty(m); return m; }
  static GameObject GO(string name,Transform parent,Mesh mesh=null,Material mat=null,bool isStatic=true){ var g=new GameObject(name); g.transform.SetParent(parent,false); if(mesh!=null){ g.AddComponent<MeshFilter>().sharedMesh=mesh; var r=g.AddComponent<MeshRenderer>(); r.sharedMaterial=mat; r.shadowCastingMode=ShadowCastingMode.Off; r.receiveShadows=false; r.lightProbeUsage=LightProbeUsage.Off; r.reflectionProbeUsage=ReflectionProbeUsage.Off; } g.isStatic=isStatic; return g; }
  static TMP_Text Text(string name,Transform parent,Vector3 pos,Vector2 size,float fontSize,string s,TextAlignmentOptions al,Color col,Material mat=null){ var g=new GameObject(name); g.transform.SetParent(parent,false); g.transform.localPosition=pos; var t=g.AddComponent<TextMeshPro>(); t.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset"); if(mat!=null) t.fontSharedMaterial=mat; t.rectTransform.sizeDelta=size; t.fontSize=fontSize; t.text=s; t.alignment=al; t.color=col; t.textWrappingMode=TextWrappingModes.Normal; return t; }

  public static string Run(){
    Directory.CreateDirectory(Gen); Directory.CreateDirectory(Root+"/Scenes"); AssetDatabase.Refresh(); meshes.Clear();
    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
    var caustic=Caustic(); var grain=Grain(); PlaceArch(); PlaceChimney();
    Action<Material> Lit(Color c,float det,float scale,float ca,float sway=0,float cull=2)=>m=>{ m.SetColor("_BaseColor",c); m.SetTexture("_DetailTex",grain); m.SetFloat("_DetailStrength",det); m.SetFloat("_DetailScale",scale); m.SetFloat("_Caustics",ca); m.SetFloat("_Sway",sway); m.SetFloat("_Cull",cull); };
    var mSand=Mat("Sable","Plongee/Lit",m=>{ Lit(Color.white,.45f,.33f,1)(m); m.SetFloat("_Occlusion",1); }); var mReef=Mat("Recif","Plongee/Lit",Lit(Color.white,.6f,.9f,.8f,1,0)); var mRock=Mat("Roche","Plongee/Lit",Lit(Color.white,.75f,.55f,.8f)); var mWreck=Mat("Epave","Plongee/Lit",Lit(Color.white,.7f,.8f,.5f,0,0)); var mGear=Mat("Equipement","Plongee/Lit",Lit(Color.white,.15f,2f,.25f)); var mGlove=Mat("Gant","Plongee/Lit",Lit(new Color(.045f,.05f,.06f),.5f,9f,.25f));
    var mFish=Mat("Poisson","Plongee/Poisson"); var mSky=Mat("Fond","Plongee/Fond"); var mSurf=Mat("Surface","Plongee/Surface"); var mSnow=Mat("Particules","Plongee/Particule",m=>m.SetFloat("_Ring",0)); var mBub=Mat("Bulles","Plongee/Particule",m=>m.SetFloat("_Ring",1)); var mRay=Mat("Rayons","Plongee/Rayons",m=>m.SetFloat("_Strength",.11f)); var mFade=Mat("Voile","Plongee/Voile",m=>m.SetColor("_Color",new Color(0,.015f,.03f,1))); var mMask=Mat("Masque","Plongee/Voile",m=>m.SetColor("_Color",new Color(.004f,.008f,.01f,1))); var mScreen=Mat("Ecran","Universal Render Pipeline/Unlit",m=>m.SetColor("_BaseColor",new Color(.005f,.02f,.035f)));

    var world=GO("Monde",null).transform; var sun=new GameObject("Soleil").AddComponent<Light>(); sun.type=LightType.Directional; sun.transform.SetParent(world); sun.transform.rotation=Quaternion.Euler(62,28,0); sun.shadows=LightShadows.None; 
    RenderSettings.skybox=mSky; RenderSettings.fog=false; RenderSettings.ambientMode=AmbientMode.Flat; RenderSettings.ambientLight=new Color(.2f,.4f,.5f); RenderSettings.sun=sun;

    // ---------- terrain ----------
    const float x0=-48,x1=66,z0=-142,z1=142,step=1.4f; const int cells=20; float cs=cells*step; int cxn=Mathf.CeilToInt((x1-x0)/cs), czn=Mathf.CeilToInt((z1-z0)/cs);
    var ground=GO("Fond marin",world).transform;
    for(int cx=0;cx<cxn;cx++) for(int cz=0;cz<czn;cz++){ var m=new MD(); for(int j=0;j<=cells;j++) for(int i=0;i<=cells;i++){ float x=x0+(cx*cells+i)*step,z=z0+(cz*cells+j)*step; var nn=NormalAt(x,z); float rock=Mathf.InverseLerp(.9f,.72f,nn.y), v=P(x*.2f,z*.2f); float reef=Mathf.Clamp01((P(x*.07f+40,z*.07f)-.5f)*4); var col=Color.Lerp(Color.Lerp(new Color(.80f,.71f,.53f),new Color(.66f,.60f,.47f),v),new Color(.40f,.36f,.31f),Mathf.Max(rock,reef*.55f)); float hy=H(x,z); m.Add(new Vector3(x,hy,z),nn,A(col,TerrainDaylight(x,hy,z))); }
      for(int j=0;j<cells;j++) for(int i=0;i<cells;i++){ int a=j*(cells+1)+i; m.Tri(a,a+cells+1,a+1); m.Tri(a+1,a+cells+1,a+cells+2);} CutChimney(m,true); var mesh=Save(m,$"Fond_{cx}_{cz}"); var g=GO(mesh.name,ground,mesh,mSand); g.AddComponent<MeshCollider>().sharedMesh=mesh; }

    // ---------- récif ----------
    var rocks=Enumerable.Range(0,4).Select(i=>Rock(2,i*3.7f+1)).ToArray(); var big=Enumerable.Range(0,4).Select(i=>Rock(3,i*5.1f+2,.8f)).ToArray();
    var branch=new[]{Branching(1),Branching(2),Branching(3)}; var fans=new[]{Fan(4),Fan(5),Fan(6)}; var brain=Brain(); var sponge=new[]{Sponge(7),Sponge(8)}; var table=new[]{Table(9),Table(10)}; var grass=new[]{Grass(11,11,.75f,.016f),Grass(12,11,.95f,.018f)}; var kelp=Grass(13,7,2.2f,.05f);
    rnd=new(21); const float dc0=16f; var reefC=new Dictionary<Vector2Int,MD>(); var rockC=new Dictionary<Vector2Int,MD>(); MD Chunk(Dictionary<Vector2Int,MD> d,Vector3 p){ var k=new Vector2Int(Mathf.FloorToInt(p.x/dc0),Mathf.FloorToInt(p.z/dc0)); if(!d.TryGetValue(k,out var m)) d[k]=m=new MD(); return m; }
    Quaternion Yaw()=>Quaternion.Euler(0,R(0,360),0); bool Clear(float x,float z)=>Vector2.Distance(new(x,z),WreckXZ)>11&&Vector2.Distance(new(x,z),Vector2.zero)>2.6f&&Vector2.Distance(new(x,z),StartXZ)>2.6f&&!InArch(x,z)&&!InChimney(x,z);
    Color[] coral={new(.95f,.42f,.30f),new(.93f,.60f,.22f),new(.80f,.35f,.62f),new(.52f,.40f,.82f),new(.90f,.83f,.48f),new(.42f,.70f,.45f)}; Color[] gorg={new(.80f,.10f,.16f),new(.62f,.16f,.50f),new(.97f,.58f,.10f),new(.86f,.22f,.12f)};
    Color Pick(Color[] a)=>a[rnd.Next(a.Length)]*R(.8f,1.1f);

    // falaise
    var wallT=GO("Tombant",world).transform; const float wz=.7f; const int wcols=24; int wn=Mathf.CeilToInt(280f/(wz*wcols)); var wallAnchors=new List<(Vector3 p,Vector3 n)>();
    for(int c0=0;c0<wn;c0++){ var m=new MD(); for(int j=0;j<=wcols;j++) for(int r=0;r<=WallRows;r++){ float z=-140+(c0*wcols+j)*wz; var p=WallPoint(z,r); var e1=WallPoint(z+.35f,r)-WallPoint(z-.35f,r); var e2=WallPoint(z,Mathf.Min(r+.5f,WallRows))-WallPoint(z,Mathf.Max(0,r-.5f)); var nn=Vector3.Cross(e2,e1).normalized; if(nn.x<0&&r<WallFace) nn=-nn; if(r>=WallFace&&nn.y<0) nn=-nn;
        float k=N3(p*.5f), k2=N3(p*1.9f+Vector3.one*3); var col=Color.Lerp(new Color(.34f,.30f,.27f),new Color(.54f,.47f,.38f),k2); if(k>.54f) col=Color.Lerp(col,new Color(.60f,.26f,.32f),.65f); else if(k<.43f) col=Color.Lerp(col,new Color(.62f,.44f,.18f),.5f); col*=Mathf.Lerp(.65f,1.05f,Mathf.InverseLerp(-.5f,.6f,nn.y)); m.Add(p,nn,A(col)); if(r>0&&r<WallRows-3&&j<wcols) wallAnchors.Add((p,nn)); }
      for(int j=0;j<wcols;j++) for(int r=0;r<WallRows;r++){ int a=j*(WallRows+1)+r,b=a+WallRows+1; m.Tri(a,a+1,b); m.Tri(a+1,b+1,b);} 
      if(Vector3.Dot(Vector3.Cross(m.v[1]-m.v[0],m.v[WallRows+1]-m.v[0]),Vector3.right)<0) for(int i=0;i<m.t.Count;i+=3){ int q=m.t[i]; m.t[i]=m.t[i+1]; m.t[i+1]=q; }
      CutChimney(m,false);
      var me=Save(m,$"Tombant_{c0}"); var g=GO(me.name,wallT,me,mRock); g.AddComponent<MeshCollider>().sharedMesh=me; }

    var archMesh=Save(ArchMesh(),"Arche"); var mArch=Mat("RocheArche","Plongee/Lit",m=>{ Lit(Color.white,.75f,.55f,.3f,0,0)(m); m.SetFloat("_Occlusion",1); }); var archG=GO("Arche",world,archMesh,mArch); archG.AddComponent<MeshCollider>().sharedMesh=archMesh;
    var chimMesh=Save(ChimMesh(),"Cheminee"); var chimG=GO("Cheminée",world,chimMesh,mArch); chimG.AddComponent<MeshCollider>().sharedMesh=chimMesh;
    { var cl=chimG.AddComponent<CaveLight>(); cl.axis=ChimPath.ToArray(); cl.light=Enumerable.Range(0,ChimPath.Count).Select(ChimLight).ToArray(); cl.radius=ChimR+.2f;
      var al=archG.AddComponent<CaveLight>(); al.axis=Enumerable.Range(0,ArchK+1).Select(k=>new Vector3(ArchCX,ArchBase+1.4f,ArchZ0+ArchLen*k/ArchK)).ToArray(); al.light=Enumerable.Range(0,ArchK+1).Select(k=>Mathf.Lerp(.75f,.2f,Mathf.Sqrt(Mathf.Min(k,ArchK-k)/(ArchK*.5f)))).ToArray(); al.radius=ArchInnerW/2+.2f; }

    var colliders=GO("Gros rochers",world).transform; var bigM=big.Select((b,i)=>Save(b,"Rocher_"+i)).ToArray(); var spots=new List<Vector4>();
    for(int i=0;i<70;i++){ float x,z; int guard=0; do{ z=R(-125,125); x=i<42?WallX(z)+R(1.5f,7f):R(0,48);} while(!Clear(x,z)&&guard++<50); float s=i<42?R(.7f,2.0f):R(.7f,2.3f); if(new Vector2(x,z).magnitude<s*1.6f+2.5f) continue; var p=new Vector3(x,H(x,z)-s*.12f,z); if(ChimDistance(p)<ChimCut+s*1.6f) continue; int k=rnd.Next(4); var g=GO("Rocher",colliders,bigM[k],mRock); g.transform.SetPositionAndRotation(p,Yaw()); g.transform.localScale=new Vector3(s,s*R(.8f,1.3f),s); g.AddComponent<MeshCollider>().sharedMesh=bigM[k]; spots.Add(new Vector4(x,p.y,z,s)); }
    for(int i=0;i<520;i++){ float z=R(-130,130),x=R()<.5f?WallX(z)+R(.5f,6f):R(-2,50); if(!Clear(x,z)) continue; float s=R(.1f,.45f); var p=new Vector3(x,H(x,z),z); if(ChimDistance(p)<ChimCut+.6f) continue; Chunk(rockC,p).Append(rocks[rnd.Next(4)],Matrix4x4.TRS(p,Yaw(),new Vector3(s*R(.8f,1.4f),s,s)),Color.white); }
    Physics.SyncTransforms();
    int corals=0; void Coral(Vector3 p,Vector3 nn,float fanBias){ if(ChimDistance(p)<ChimCut+.8f) return; corals++; var c=Chunk(reefC,p); float q=R(); var up=Vector3.Slerp(Vector3.up,nn,nn.y<.5f?.72f:.5f).normalized; var rot=Quaternion.FromToRotation(Vector3.up,up)*Yaw();
      if(R()<fanBias){ var flow=Quaternion.LookRotation(Vector3.ProjectOnPlane(new Vector3(R(-.35f,.35f),R(-.2f,.2f),1),up).normalized,up); c.Append(fans[rnd.Next(3)],Matrix4x4.TRS(p-up*.03f,flow,Vector3.one*R(.6f,1.75f)),Pick(gorg)); return; }
      if(q<.38f) c.Append(branch[rnd.Next(3)],Matrix4x4.TRS(p,rot,Vector3.one*R(.45f,1.05f)),Pick(coral)); else if(q<.60f) c.Append(brain,Matrix4x4.TRS(p,rot,Vector3.one*R(.12f,.42f)),Color.Lerp(Pick(coral),new Color(.7f,.7f,.4f),.4f)); else if(q<.84f) c.Append(sponge[rnd.Next(2)],Matrix4x4.TRS(p,rot,Vector3.one*R(.4f,.95f)),Pick(coral)); else c.Append(table[rnd.Next(2)],Matrix4x4.TRS(p,Quaternion.Slerp(rot,Yaw(),.7f),Vector3.one*R(.4f,1.0f)),Pick(coral)); }
    for(int i=0;i<2500;i++){ var a=wallAnchors[rnd.Next(wallAnchors.Count)]; if(P(a.p.z*.09f+7,a.p.y*.16f)<.36f) continue; if(InArch(a.p.x,a.p.z)&&a.p.y<ArchBase+ArchInnerH+ArchThick+1.5f) continue; if(Mathf.Abs(a.p.z-ChimZ)<4.6f&&Mathf.Abs(a.p.y-ChimExit.y)<4.6f) continue; if(Vector2.Distance(new(a.p.x,a.p.z),StartXZ)<2.6f) continue; Coral(a.p,a.n,a.n.y>.75f?.12f:.55f); }
    { var av=archMesh.vertices; var an=archMesh.normals; int placed=0; for(int i=0;i<4000&&placed<110;i++){ int k=rnd.Next(av.Length); var p=av[k]; var nn=an[k]; if(nn.y<-.15f||p.y<H(p.x,p.z)+.15f) continue; if(new Vector2(p.x-ArchCX,p.y-ArchBase).magnitude<ArchInnerW/2+.9f) continue; Coral(p,nn,.45f); placed++; } }
    for(int i=0;i<34;i++){ float a=R(0,6.28f), r=R(4.6f,6.0f); float x=ChimTop.x+Mathf.Cos(a)*r, z=ChimZ+Mathf.Sin(a)*r; Coral(new Vector3(x,H(x,z),z),NormalAt(x,z),.35f); }
    for(int i=0;i<26;i++){ float a=R(0,6.28f), r=R(4.4f,5.4f); float y=ChimExit.y+Mathf.Sin(a)*r, z=ChimZ+Mathf.Cos(a)*r; if(y<H(ChimExit.x+1,z)+.3f) continue; var p=new Vector3(WallFaceX(y,z)+.05f,y,z); Coral(p,new Vector3(1,.2f,0).normalized,.6f); }
    foreach(var s in spots){ int k=Mathf.RoundToInt(s.w*4); for(int i=0;i<k;i++){ float a=R(0,6.28f),r=R(.1f,1.0f)*s.w; if(Physics.Raycast(new Vector3(s.x+Mathf.Cos(a)*r,s.y+s.w*2.5f+1,s.z+Mathf.Sin(a)*r),Vector3.down,out var hit,12)&&Clear(hit.point.x,hit.point.z)) Coral(hit.point,hit.normal,.3f); } }
    for(int i=0;i<260;i++){ float z=R(-125,125),x=R(-2,46); if(!Clear(x,z)||P(x*.07f+40,z*.07f)<.5f) continue; Coral(new Vector3(x,H(x,z)-.03f,z),NormalAt(x,z),.2f); }
    int tufts=0; for(int i=0;i<9000&&tufts<1300;i++){ float z=R(-130,130); bool top=R()<.45f; float x=top?R(-34,WallX(z)-7f):R(2,48); if(!Clear(x,z)||P(x*.06f+90,z*.06f+11)<.55f) continue; var p=new Vector3(x,H(x,z),z); if(ChimDistance(p)<ChimCut+.6f) continue; Chunk(reefC,p).Append(grass[rnd.Next(2)],Matrix4x4.TRS(p,Yaw(),Vector3.one*R(.8f,1.3f)),Color.Lerp(new Color(.25f,.42f,.14f),new Color(.38f,.50f,.17f),R())); tufts++; }

    // ---------- épave ----------
    var wm=Save(Wreck(),"Epave"); var w=GO("Épave",world,wm,mWreck); w.transform.SetPositionAndRotation(new Vector3(WreckXZ.x,H(WreckXZ.x,WreckXZ.y)-.7f,WreckXZ.y),Quaternion.Euler(3,-24,13)); w.AddComponent<MeshCollider>().sharedMesh=wm; Physics.SyncTransforms();
    rnd=new(44); for(int i=0;i<70;i++){ var o=w.transform.TransformPoint(new Vector3(R(-2.4f,2.4f),0,R(-9,9))); o.y=-2; if(Physics.Raycast(o,Vector3.down,out var hit,60)&&hit.collider.gameObject==w) Coral(hit.point,hit.normal.y<0?-hit.normal:hit.normal,.4f); }
    var reefT=GO("Récif",world).transform; foreach(var kv in reefC) { var me=Save(kv.Value,$"Recif_{kv.Key.x}_{kv.Key.y}"); GO(me.name,reefT,me,mReef).layer=DecorLayer;} foreach(var kv in rockC){ var me=Save(kv.Value,$"Pierres_{kv.Key.x}_{kv.Key.y}"); GO(me.name,reefT,me,mRock).layer=DecorLayer;} 

    // ---------- mouillage, fil d'Ariane ----------
    var line=new MD(); float gy=H(0,0); line.Tube(Enumerable.Range(0,13).Select(i=>new Vector3(Mathf.Sin(i*.5f)*.05f,Mathf.Lerp(.2f,gy,i/12f),0)).ToList(),u=>.016f,6,u=>A(new Color(.85f,.82f,.7f)),false); line.Append(Ico(2),Matrix4x4.TRS(new(0,-.02f,0),Quaternion.identity,new Vector3(.34f,.3f,.34f)),A(new Color(.95f,.28f,.06f))); line.Box(new(0,gy+.12f,0),new(.4f,.28f,.4f),A(new Color(.42f,.42f,.4f)));
    line.Tube(Enumerable.Range(0,90).Select(i=>{ float u=i/89f; float x=Mathf.Lerp(0,WreckXZ.x-6,u)+Mathf.Sin(u*9)*1.6f*u*(1-u)*4*.5f,z=Mathf.Lerp(.4f,WreckXZ.y-8,u); return new Vector3(x,H(x,z)+.28f,z);} ).ToList(),u=>.013f,5,u=>A(new Color(1f,.82f,.08f)),false); GO("Mouillage et fil d'Ariane",world,Save(line,"Mouillage"),mGear);
    foreach(int d in new[]{1,3,5,10,15}) { var t=Text($"Repère {d} m",world,new Vector3(.12f,-d,-.02f),new(.4f,.15f),1.3f,$"<b>{d} m</b>",TextAlignmentOptions.Left,new Color(1,.88f,.35f)); }

    // ---------- surface et rayons ----------
    var sq=new MD(); int sn=16; for(int j=0;j<=sn;j++)for(int i=0;i<=sn;i++) sq.Add(new Vector3((i/(float)sn-.5f)*150,0,(j/(float)sn-.5f)*150),Vector3.down,Color.white); for(int j=0;j<sn;j++)for(int i=0;i<sn;i++){ int a=j*(sn+1)+i; sq.Tri(a,a+1,a+sn+1); sq.Tri(a+1,a+sn+2,a+sn+1);} var surface=GO("Surface de l'eau",world,Save(sq,"Surface"),mSurf,false);
    var rayMesh=new Mesh{name="Rayon"}; { var vs=new List<Vector3>(); var uv=new List<Vector2>(); var tr=new List<int>(); for(int k=0;k<2;k++){ float a=k*Mathf.PI/2; var s=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)); int i=vs.Count; vs.AddRange(new[]{-s*.8f,s*.8f,s*2.1f+Vector3.down*12,-s*2.1f+Vector3.down*12}); uv.AddRange(new Vector2[]{new(0,1),new(1,1),new(1,0),new(0,0)}); tr.AddRange(new[]{i,i+1,i+2,i,i+2,i+3}); } rayMesh.SetVertices(vs); rayMesh.SetUVs(0,uv); rayMesh.SetTriangles(tr,0); rayMesh.RecalculateBounds(); meshes.Add(rayMesh);} 
    var rays=GO("Rayons de soleil",world,null,null,false).transform; rnd=new(5); for(int i=0;i<9;i++){ var g=GO("Rayon",rays,rayMesh,mRay,false); g.transform.position=new Vector3(R(-9,18),-.3f,R(-22,40)); g.transform.rotation=Quaternion.FromToRotation(Vector3.down,(sun.transform.forward+Vector3.down*.8f).normalized)*Yaw(); g.transform.localScale=new Vector3(R(.6f,1.5f),1,R(.6f,1.5f)); }

    // ---------- plongeur ----------
    Physics.SyncTransforms(); float startGround=Physics.Raycast(new Vector3(StartXZ.x,1,StartXZ.y),Vector3.down,out var startHit,40)?startHit.point.y:H(StartXZ.x,StartXZ.y);
    var startEye=new Vector3(StartXZ.x,Mathf.Max(-StartDepth,startGround+1f),StartXZ.y); var startLook=Quaternion.LookRotation(new Vector3(-StartXZ.x,0,-StartXZ.y));
    var rig=new GameObject("Plongeur"); rig.transform.SetPositionAndRotation(startEye,startLook); var cc=rig.AddComponent<CharacterController>(); cc.radius=.28f; cc.height=.7f; cc.slopeLimit=90; cc.stepOffset=.1f; cc.skinWidth=.03f; cc.minMoveDistance=0;
    var off=new GameObject("Camera Offset").transform; off.SetParent(rig.transform,false); var camGo=new GameObject("Main Camera"){tag="MainCamera"}; camGo.transform.SetParent(off,false); var cam=camGo.AddComponent<Camera>(); cam.nearClipPlane=.05f; cam.farClipPlane=38; cam.gameObject.AddComponent<DecorCulling>(); cam.clearFlags=CameraClearFlags.Skybox; cam.backgroundColor=Color.black; cam.allowHDR=false; cam.fieldOfView=75; camGo.AddComponent<AudioListener>(); var cd=camGo.AddComponent<UniversalAdditionalCameraData>(); cd.renderPostProcessing=false; cd.renderShadows=false; cd.requiresColorOption=CameraOverrideOption.Off; cd.requiresDepthOption=CameraOverrideOption.Off;
    Driver(camGo,"<XRHMD>/centerEyePosition","<XRHMD>/centerEyeRotation","<XRHMD>/trackingState");
    var xo=rig.AddComponent<XROrigin>(); xo.Camera=cam; xo.CameraFloorOffsetObject=off.gameObject; xo.Origin=rig; xo.RequestedTrackingOriginMode=XROrigin.TrackingOriginMode.Device; xo.CameraYOffset=0;
    var (lh,lg)=Hand(off,true,mGlove); var (rh,rg)=Hand(off,false,mGlove);
    var dc=rig.AddComponent<DiverController>(); dc.head=camGo.transform; dc.leftHand=lh; dc.rightHand=rh; foreach(var (g,l) in new[]{(lg,true),(rg,false)}){ var gh=g.gameObject.AddComponent<GloveHand>(); gh.diver=dc; gh.left=l; }
    var dp=rig.AddComponent<DesktopPreview>(); dp.head=camGo.transform; dp.leftHand=lh; dp.rightHand=rh; dp.leftGlove=lg; dp.rightGlove=rg;

    // lampe de plongée tenue dans la main droite : le faisceau part de la tête de la lampe, vers où la main la pointe
    var mGlow=Mat("LampeAllumee","Universal Render Pipeline/Unlit",m=>m.SetColor("_BaseColor",new Color(1f,.95f,.82f)));
    { Color body=A(new Color(.05f,.05f,.055f)), band=A(new Color(.95f,.72f,.08f)), metal=A(new Color(.62f,.64f,.66f)), glass=A(new Color(.10f,.12f,.14f));
      var lm=new MD(); lm.Tube(new[]{new Vector3(0,0,-.088f),new Vector3(0,0,-.075f),new Vector3(0,0,.02f),new Vector3(0,0,.05f),new Vector3(0,0,.085f),new Vector3(0,0,.104f)},u=>u<.1f?.0165f:u<.55f?.0185f:u<.72f?.021f:.028f,18,u=>u<.1f?body:u<.5f?body:u<.75f?band:band,false);
      lm.Tube(new[]{new Vector3(0,0,.100f),new Vector3(0,0,.109f)},u=>.0292f,18,u=>metal,false);
      void Disc(MD m,float z,float r,Color c){ int ctr=m.Add(new Vector3(0,0,z),Vector3.forward,c); for(int i=0;i<=18;i++){ float a=i*Mathf.PI*2/18; m.Add(new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,z),Vector3.forward,c); } for(int i=0;i<18;i++) m.Tri(ctr,ctr+1+i,ctr+2+i); }
      Disc(lm,.106f,.0285f,glass); Disc(lm,-.088f,.0165f,body);
      lm.Box(new(0,.019f,-.015f),new(.006f,.004f,.012f),band);
      var torch=GO("Lampe de plongée",rh,Save(lm,"LampeMain"),mGear,false); torch.transform.localPosition=new(-.012f,-.030f,-.008f); // dans le creux formé par les doigts refermés (mesuré sur le gant)
      var gm=new MD(); Disc(gm,0,.024f,Color.white); var glow=GO("Verre allumé",torch.transform,Save(gm,"LampeVerre"),mGlow,false); glow.transform.localPosition=new(0,0,.1075f); var gr=glow.GetComponent<Renderer>(); gr.enabled=false; dc.lampGlow=gr;
      var lampT=new GameObject("Faisceau").transform; lampT.SetParent(torch.transform,false); lampT.localPosition=new(0,0,.115f); dc.lamp=lampT;
      rg.GetComponent<GloveHand>().minimumCurl=.72f; }

    // inflateur du gilet, main gauche : le corps suit l'axe de la poignee, les boutons sont sous le pouce
    Color blk=A(new Color(.075f,.078f,.085f)), gry=A(new Color(.34f,.35f,.37f)); var inf=new MD(); inf.Tube(new[]{new Vector3(0,0,-.085f),new Vector3(0,0,-.06f),new Vector3(0,0,-.058f),new Vector3(0,0,.03f),new Vector3(0,0,.034f),new Vector3(0,0,.066f)},u=>u<.1f?.016f:u<.3f?.020f:u<.7f?.0165f:.0215f,16,u=>u>.7f?gry:blk); inf.Tube(new[]{new Vector3(0,-.012f,.050f),new Vector3(0,-.042f,.056f),new Vector3(0,-.052f,.058f)},u=>u<.6f?.012f:.016f,12,u=>blk); inf.Tube(new[]{new Vector3(-.012f,0,.045f),new Vector3(-.036f,0,.038f),new Vector3(-.044f,0,.020f)},u=>.008f,10,u=>A(new Color(.62f,.64f,.66f)));
    var inflG=GO("Inflateur",lh,Save(inf,"Inflateur"),mGear,false); inflG.transform.localPosition=new(0,0,.012f);
    MD Btn(Color col){ var m=new MD(); m.Tube(new[]{new Vector3(0,-.006f,0),new Vector3(0,.006f,0)},u=>.0125f,16,u=>col); return m; }
    var b1=GO("Bouton gonfler",inflG.transform,Save(Btn(A(new Color(.10f,.62f,.25f))),"BoutonGonfler"),mGear,false); b1.transform.localPosition=new(0,.0235f,.050f);
    var b2=GO("Bouton purger",inflG.transform,Save(Btn(A(new Color(.80f,.10f,.08f))),"BoutonPurger"),mGear,false); b2.transform.localPosition=new(0,0,.080f); b2.transform.localRotation=Quaternion.FromToRotation(Vector3.up,Vector3.forward);
    Text("Plus",b1.transform,new(0,.0142f,0),new(.03f,.03f),.16f,"<b>+</b>",TextAlignmentOptions.Center,Color.white).transform.localRotation=Quaternion.LookRotation(Vector3.down,Vector3.forward); Text("Moins",b2.transform,new(0,.0142f,0),new(.03f,.03f),.16f,"<b>–</b>",TextAlignmentOptions.Center,Color.white).transform.localRotation=Quaternion.LookRotation(Vector3.down,Vector3.back);
    var hoseEnd=new GameObject("Raccord tuyau").transform; hoseEnd.SetParent(inflG.transform,false); hoseEnd.localPosition=new(0,0,-.085f); hoseEnd.localRotation=Quaternion.identity; var lpEnd=new GameObject("Raccord direct system").transform; lpEnd.SetParent(inflG.transform,false); lpEnd.localPosition=new(-.044f,0,.020f);
    void Hose(string n,Transform e,float r,float ri,Vector3 sh){ var g=new GameObject(n); g.transform.SetParent(rig.transform,false); g.AddComponent<MeshFilter>(); var mr=g.AddComponent<MeshRenderer>(); mr.sharedMaterial=mGear; mr.shadowCastingMode=ShadowCastingMode.Off; var h=g.AddComponent<FlexibleHose>(); h.end=e; h.radius=r; h.ridge=ri; h.shoulderOffset=sh; }
    Hose("Tuyau annelé",hoseEnd,.0165f,.0022f,new(-.09f,-.07f,.08f)); Hose("Direct system",lpEnd,.0055f,0,new(-.12f,-.07f,.06f));
    var iv=inflG.AddComponent<Inflator>(); iv.diver=dc; iv.inflateButton=b1.transform; iv.deflateButton=b2.transform; lg.GetComponent<GloveHand>().minimumCurl=.72f; iv.purgeBubbles=Bubbles(inflG.transform,mBub); iv.purgeBubbles.transform.localPosition=new(0,-.05f,.058f); iv.purgeBubbles.name="Bulles de purge";

    // buste et bras en neoprene
    var bodyG=new GameObject("Buste"); bodyG.transform.SetParent(rig.transform,false); var bd=bodyG.AddComponent<DiverBody>(); bd.head=camGo.transform; bd.leftHand=lh; bd.rightHand=rh; var mount=new GameObject("Support avant-bras droit").transform; mount.SetParent(rig.transform,false);
    foreach(var l in new[]{true,false}){ var g=new GameObject(l?"Bras gauche":"Bras droit"); g.transform.SetParent(rig.transform,false); g.AddComponent<MeshFilter>(); var mr=g.AddComponent<MeshRenderer>(); mr.sharedMaterial=mGear; mr.shadowCastingMode=ShadowCastingMode.Off; var a=g.AddComponent<DiverArm>(); a.body=bd; a.left=l; a.glove=l?lg:rg; a.wristBone=a.glove.GetComponentsInChildren<Transform>().First(t=>t.name==(l?"L_Wrist":"R_Wrist")); if(!l) a.wristMount=mount; }
    foreach(var h in rig.GetComponentsInChildren<FlexibleHose>()) h.body=bd;

    // masque et voile
    var mk=new MD(); int ms=64; for(int i=0;i<ms;i++){ float a=i*Mathf.PI*2/ms; float cx=Mathf.Cos(a),sy=Mathf.Sin(a); var p=new Vector3(Mathf.Sign(cx)*Mathf.Pow(Mathf.Abs(cx),.7f)*.130f,Mathf.Sign(sy)*Mathf.Pow(Mathf.Abs(sy),.7f)*(sy>0?.092f:.100f),0); if(sy<0) p.y+=.022f*Mathf.Exp(-p.x*p.x/.0005f); mk.Add(p,Vector3.back,new Color(1,1,1,0)); mk.Add(p*1.14f,Vector3.back,Color.white); mk.Add(p*3f+Vector3.back*.02f,Vector3.back,Color.white);} for(int i=0;i<ms;i++){ int a=i*3,b=(i+1)%ms*3; for(int k=0;k<2;k++){ mk.Tri(a+k,b+k,a+k+1); mk.Tri(b+k,b+k+1,a+k+1);} } var mask=GO("Masque",camGo.transform,Save(mk,"Masque"),mMask,false); mask.transform.localPosition=new(0,0,.1f);
    var fq=new MD(); fq.Add(new(-1,-1,0),Vector3.back,Color.white); fq.Add(new(1,-1,0),Vector3.back,Color.white); fq.Add(new(1,1,0),Vector3.back,Color.white); fq.Add(new(-1,1,0),Vector3.back,Color.white); fq.Tri(0,2,1); fq.Tri(0,3,2); var fader=GO("Voile",camGo.transform,Save(fq,"Voile"),mFade,false); fader.transform.localPosition=new(0,0,.2f);
    var over=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF Overlay Material.mat")){name="Texte devant",renderQueue=4050}; AssetDatabase.DeleteAsset(Gen+"/TexteDevant.mat"); AssetDatabase.CreateAsset(over,Gen+"/TexteDevant.mat"); var msg=Text("Message",camGo.transform,new(0,0,1.8f),new(1.5f,1f),.75f,"",TextAlignmentOptions.Center,Color.white,over);

    // panneau d'aide devant les yeux
    var pq=new MD(); pq.Add(new(-.62f,-.15f,0),Vector3.back,Color.white); pq.Add(new(.62f,-.15f,0),Vector3.back,Color.white); pq.Add(new(.62f,.15f,0),Vector3.back,Color.white); pq.Add(new(-.62f,.15f,0),Vector3.back,Color.white); pq.Tri(0,2,1); pq.Tri(0,3,2); var pg=GO("Panneau d'aide",camGo.transform,Save(pq,"PanneauAide"),mFade,false); pg.transform.localPosition=new(0,.16f,1.62f);
    var notice=camGo.AddComponent<DiveNotice>(); notice.panel=pg.GetComponent<Renderer>(); notice.message=Text("Message d'aide",camGo.transform,new(0,.16f,1.6f),new(1.3f,.4f),.80f,"",TextAlignmentOptions.Center,Color.white,over);
    var arr=new MD(); arr.Box(new(0,.012f,0),new(.007f,.014f,.003f),A(new Color(1f,.55f,.1f))); { int a0=arr.Add(new(-.022f,.024f,-.003f),Vector3.back,new Color(1f,.55f,.1f,0)); arr.Add(new(.022f,.024f,-.003f),Vector3.back,new Color(1f,.55f,.1f,0)); arr.Add(new(0,.052f,-.003f),Vector3.back,new Color(1f,.55f,.1f,0)); arr.Tri(a0,a0+2,a0+1); } var arrow=GO("Flèche lever",rig.transform,Save(arr,"FlecheLever"),mGear,false);
    iv.notice=notice; iv.body=bd; iv.raiseArrow=arrow.transform;

    // ordinateur de plongée
    Color sil=A(new Color(.60f,.62f,.64f)), dk=A(new Color(.035f,.037f,.042f)); var pc=new MD();
    void Plate(Vector2[] o,float zf,float zb,float inset,Color col){ int nP=o.Length; int cF=pc.Add(new(0,0,zf),Vector3.back,col); int f0=pc.v.Count; foreach(var q in o) pc.Add(new(q.x*inset,q.y*inset,zf),Vector3.back,col); int s0=pc.v.Count; foreach(var q in o){ var nn=new Vector3(q.x,q.y,-.02f).normalized; pc.Add(new(q.x*inset,q.y*inset,zf),nn,col); pc.Add(new(q.x,q.y,zb),nn,col);} for(int i=0;i<nP;i++){ int j=(i+1)%nP; pc.Tri(cF,f0+j,f0+i); pc.Tri(s0+i*2,s0+j*2,s0+i*2+1); pc.Tri(s0+j*2,s0+j*2+1,s0+i*2+1);} }
    Vector2[] Oct(float w2,float h2,float cx,float cy)=>new Vector2[]{new(w2,-h2+cy),new(w2,h2-cy),new(w2-cx,h2),new(-w2+cx,h2),new(-w2,h2-cy),new(-w2,-h2+cy),new(-w2+cx,-h2),new(w2-cx,-h2)};
    Plate(Oct(.053f,.047f,.014f,.016f),-.006f,.010f,.95f,sil); Plate(Oct(.0485f,.0430f,.012f,.013f),-.0085f,-.004f,.97f,dk); pc.Box(new(0,0,.013f),new(.020f,.034f,.004f),dk); pc.Tube(Enumerable.Range(0,21).Select(i=>{ float a=i/20f*Mathf.PI*2; return new Vector3(0,Mathf.Cos(a)*.0425f,.052f+Mathf.Sin(a)*.0415f);} ).ToList(),u=>.0035f,4,u=>dk,false); foreach(var bx in new[]{-.013f,.013f}) pc.Tube(Enumerable.Range(0,21).Select(i=>{ float a=i/20f*Mathf.PI*2; return new Vector3(bx,Mathf.Cos(a)*.0425f,.052f+Mathf.Sin(a)*.0415f);} ).ToList(),u=>.0035f,4,u=>dk,false);
    foreach(var sx in new[]{-1,1}) foreach(var sy in new[]{-1,1}){ var ctr=new Vector3(sx*.0475f,sy*.0405f,.001f); var dir=new Vector3(sx,sy*.9f,0).normalized; pc.Tube(new[]{ctr-dir*.006f,ctr+dir*.0045f},u=>.0085f,12,u=>sil,false); pc.Tube(new[]{ctr,ctr+dir*.0075f},u=>.0062f,12,u=>dk); }
    var comp=GO("Ordinateur de plongée",mount,Save(pc,"Ordinateur"),mGear,false); comp.transform.localPosition=new Vector3(0,.052f,-.060f); comp.transform.localRotation=Quaternion.LookRotation(Vector3.down,Vector3.right);
    MD QuadMD(float x,float y){ var q=new MD(); q.Add(new(0,-y/2,0),Vector3.back,Color.white); q.Add(new(x,-y/2,0),Vector3.back,Color.white); q.Add(new(x,y/2,0),Vector3.back,Color.white); q.Add(new(0,y/2,0),Vector3.back,Color.white); q.Tri(0,2,1); q.Tri(0,3,2); return q; }
    Renderer Band(string n,float x,float y,float ww,float hh,float z,Material m){ var g=GO(n,comp.transform,Save(QuadMD(ww,hh),n),m,false); g.transform.localPosition=new(x,y,z); return g.GetComponent<Renderer>(); }
    var mBar=Mat("Barre","Universal Render Pipeline/Unlit",m=>m.SetColor("_BaseColor",Color.white)); var mLine=Mat("Filet","Universal Render Pipeline/Unlit",m=>m.SetColor("_BaseColor",new Color(.5f,.55f,.55f)));
    Band("Écran",-.040f,0,.080f,.066f,-.0088f,mScreen); Band("Filet haut",-.039f,.0115f,.078f,.0006f,-.0090f,mLine); Band("Filet bas",-.039f,-.0085f,.078f,.0006f,-.0090f,mLine); Band("Filet vertical",.0005f,.0015f,.0005f,.0185f,-.0090f,mLine);
    Color mint=new(.30f,.90f,.70f); TMP_Text T(string n,float x,float y,float ww,float fs,string s,TextAlignmentOptions al,Color c)=>Text(n,comp.transform,new(x,y,-.0095f),new(ww,.02f),fs,s,al,c);
    var ui=comp.AddComponent<DiveComputer>(); ui.diver=dc; var L=TextAlignmentOptions.Left; var Rr=TextAlignmentOptions.Right;
    ui.depthText=T("Profondeur",-.0165f,.0220f,.045f,.185f,"2.4",L,Color.white); T("Titre max",.0310f,.0298f,.016f,.042f,"MAX",Rr,mint); ui.maxText=T("Profondeur max",.0235f,.0205f,.031f,.125f,"2.4",Rr,Color.white);
    ui.timeText=T("Durée",-.0255f,.0015f,.028f,.155f,"0:",Rr,Color.white); ui.secondsText=T("Secondes",-.0050f,.0052f,.012f,.080f,"00",L,Color.white); T("Titre durée",-.0050f,-.0048f,.012f,.037f,"DTIME",L,mint);
    ui.noDecoLabel=T("Titre NO DECO",.0090f,.0030f,.015f,.044f,"NO\nDECO",L,mint); ui.noDecoText=T("NO DECO",.0265f,.0015f,.025f,.160f,"99",Rr,Color.white);
    ui.tankText=T("Pression",-.0235f,-.0180f,.031f,.160f,"200",L,Color.white); T("Titre bar",-.0005f,-.0205f,.014f,.050f,"BAR",L,mint); T("Titre TTR",.0160f,-.0205f,.014f,.050f,"TTR",L,mint); ui.ttrText=T("TTR",.0290f,-.0180f,.020f,.125f,"99:",Rr,Color.white);
    ui.ascentBar=Band("Barre remontée",-.039f,.0115f,.038f,.0022f,-.0092f,mBar); ui.nitrogenBar=Band("Barre azote",.001f,.0115f,.038f,.0022f,-.0092f,mBar); ui.tankBar=Band("Barre pression",-.039f,-.0085f,.078f,.0022f,-.0092f,mBar); ui.alertBand=Band("Bandeau alerte",-.040f,-.0295f,.080f,.0070f,-.0092f,mBar); ui.statusText=T("État",0,-.0295f,.078f,.050f,"AIR 21%",TextAlignmentOptions.Center,mint);

    AudioSource Src(Transform p,string clip,float vol,bool loop,bool play,float spatial=0){ var a=p.gameObject.AddComponent<AudioSource>(); a.clip=clip==null?null:AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{clip}.wav"); a.volume=vol; a.loop=loop; a.playOnAwake=play; a.spatialBlend=spatial; return a; }
    ui.beeper=Src(comp.transform,"Bip",.5f,false,false,.6f); dc.inflateAudio=Src(rig.transform,"Gilet",.3f,true,false); Src(world,"Ambiance",.35f,true,true); 
    var reg=new GameObject("Détendeur").transform; reg.SetParent(camGo.transform,false); reg.localPosition=new(0,-.11f,.07f); var br=reg.gameObject.AddComponent<Breathing>(); br.diver=dc; br.source=Src(reg,null,.8f,false,false); br.inhale=AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"/Audio/Inspiration.wav"); br.exhale=AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"/Audio/Expiration.wav");
    br.bubbles=Bubbles(reg,mBub); Snow(camGo.transform,mSnow); Mist(camGo.transform,Mat("Brume","Plongee/Brume",m=>m.SetFloat("_Glow",1.5f))); camGo.transform.Find("Voiles de brume").gameObject.AddComponent<MistOcclusion>().viewer=camGo.transform;
    var ds=rig.AddComponent<DiveSession>(); ds.diver=dc; ds.computer=ui; ds.fader=fader.GetComponent<Renderer>(); ds.message=msg;
    var tel=rig.AddComponent<DiveTelemetry>(); tel.diver=dc; tel.computer=ui; tel.session=ds; tel.breathing=br;

    // ---------- binômes : les autres casques, vus comme un plongeur simple ----------
    var buddiesG=new GameObject("Binômes"); var bm=buddiesG.AddComponent<BuddyManager>(); bm.viewer=camGo.transform; bm.self=dc; tel.buddies=bm;
    { Color suitC=A(new Color(.05f,.055f,.065f)), tankC=A(new Color(.86f,.64f,.10f)), grey=A(new Color(.55f,.57f,.6f)), glass=A(new Color(.10f,.22f,.32f)), finC=A(new Color(.06f,.06f,.07f)), finTip=A(new Color(.95f,.78f,.12f)), skin=A(new Color(.80f,.62f,.50f));
      // ellipsoïde le long d'un axe
      void Ell(MD m,Vector3 c,Vector3 axis,float len,float r,Color col){ axis=axis.normalized; var path=Enumerable.Range(0,11).Select(i=>c+axis*len*(i/10f-.5f)).ToList(); m.Tube(path,u=>Mathf.Max(.004f,r*Mathf.Sqrt(Mathf.Max(0,1-(2*u-1)*(2*u-1)))),14,u=>col,false); }
      var root=new GameObject("Binôme (modèle)"); root.transform.SetParent(buddiesG.transform,false); root.SetActive(false);
      var rd=root.AddComponent<RemoteDiver>(); bm.template=rd;
      // tête : cagoule, masque, détendeur
      var hd=new MD(); Ell(hd,Vector3.zero,Vector3.forward,.25f,.115f,suitC); hd.Box(new(0,.012f,.105f),new(.078f,.047f,.022f),finC); hd.Box(new(0,.014f,.126f),new(.062f,.036f,.006f),glass);
      hd.Tube(new[]{new Vector3(0,-.062f,.10f),new Vector3(0,-.07f,.165f)},u=>.026f,12,u=>finC); hd.Box(new(0,-.02f,.09f),new(.05f,.03f,.02f),skin);
      var headG=GO("Tête",root.transform,Save(hd,"Binome_Tete"),mGear,false); rd.head=headG.transform;
      // corps : cou, buste, bouteille, bras
      var bdm=new MD(); bdm.Tube(new[]{new Vector3(0,-.07f,-.03f),new Vector3(0,-.12f,-.16f)},u=>.06f,12,u=>suitC);
      Ell(bdm,new(0,-.17f,-.47f),new(0,-.06f,-1),.80f,.185f,suitC);
      bdm.Tube(new[]{new Vector3(0,.035f,-.20f),new Vector3(0,.035f,-.24f),new Vector3(0,-.01f,-.86f),new Vector3(0,-.01f,-.88f)},u=>u<.02f||u>.98f?.06f:.088f,16,u=>tankC);
      bdm.Tube(new[]{new Vector3(0,.04f,-.20f),new Vector3(0,.05f,-.13f)},u=>.024f,10,u=>grey);
      foreach(var sd in new[]{-1f,1f}){ bdm.Tube(new[]{new Vector3(sd*.19f,-.13f,-.22f),new Vector3(sd*.27f,-.30f,-.04f),new Vector3(sd*.16f,-.33f,.17f)},u=>Mathf.Lerp(.062f,.045f,u),10,u=>suitC); Ell(bdm,new(sd*.15f,-.335f,.21f),Vector3.forward,.12f,.05f,finC); }
      GO("Corps",root.transform,Save(bdm,"Binome_Corps"),mGear,false);
      // gilet : maillage blanc, teinté par plongeur (couleur de la page de suivi)
      var vm=new MD(); Ell(vm,new(0,-.155f,-.40f),new(0,-.06f,-1),.52f,.20f,A(Color.white));
      rd.vest=GO("Gilet",root.transform,Save(vm,"Binome_Gilet"),mGear,false).GetComponent<Renderer>();
      // jambes et palmes, pivot à la hanche pour le battement
      foreach(var sd in new[]{-1f,1f}){ var hip=new GameObject(sd<0?"Jambe gauche":"Jambe droite").transform; hip.SetParent(root.transform,false); hip.localPosition=new(sd*.085f,-.22f,-.84f);
        var lm=new MD(); lm.Tube(new[]{Vector3.zero,new Vector3(0,-.02f,-.42f),new Vector3(0,-.01f,-.82f)},u=>Mathf.Lerp(.078f,.048f,u),12,u=>suitC);
        lm.Box(new(0,-.01f,-1.05f),new(.10f,.012f,.22f),finC); lm.Box(new(0,-.01f,-1.30f),new(.10f,.010f,.05f),finTip);
        GO("Palme",hip,Save(lm,sd<0?"Binome_JambeG":"Binome_JambeD"),mGear,false); if(sd<0) rd.legLeft=hip; else rd.legRight=hip; }
      rd.bubbles=Bubbles(headG.transform,mBub); rd.bubbles.transform.localPosition=new(0,-.05f,.17f);
      { var bl=new MD(); bl.Tube(new[]{new Vector3(.15f,-.335f,.17f),new Vector3(.15f,-.335f,.30f),new Vector3(.15f,-.335f,.34f)},u=>u<.7f?.02f:.03f,12,u=>u<.7f?A(new Color(.05f,.05f,.055f)):A(new Color(.95f,.72f,.08f)),false); GO("Lampe",root.transform,Save(bl,"Binome_Lampe"),mGear,false);
        var bg=new MD(); Ell(bg,new(.15f,-.335f,.345f),Vector3.forward,.03f,.027f,Color.white); rd.lampGlow=GO("Lampe allumée",root.transform,Save(bg,"Binome_LampeVerre"),mGlow,false).GetComponent<Renderer>(); rd.lampGlow.enabled=false; }
      rd.label=Text("Étiquette",root.transform,new(0,.45f,0),new(2.2f,.6f),1.0f,"Binôme",TextAlignmentOptions.Center,Color.white); }
    var env=new GameObject("Environnement sous-marin").AddComponent<UnderwaterEnvironment>(); env.causticTexture=caustic; env.sun=sun; env.diver=dc; env.waterSurface=surface.transform;

    // ardoise d'instructions
    var slate=new MD(); slate.Box(Vector3.zero,new(.47f,.36f,.012f),A(new Color(.80f,.84f,.84f))); slate.Box(new(0,.375f,0),new(.1f,.03f,.02f),A(new Color(.95f,.45f,.05f))); var sl=GO("Ardoise",world,Save(slate,"Ardoise"),mGear,false); var slFwd=startLook*Vector3.forward; var slRight=startLook*Vector3.right; sl.transform.position=startEye+slFwd*1.75f+slRight*.85f+Vector3.down*.05f; sl.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(sl.transform.position-startEye,Vector3.up));
    Text("Consignes",sl.transform,new(0,0,-.016f),new(.86f,.66f),.36f,"<size=135%><b>Ta plongée</b></size>\n<b>Stick droit</b> : palmer vers où tu regardes\n<b>Pour tourner</b> : tourne la tête ou le corps\n<b>Poignées</b> : serrer et tirer l'eau pour nager\n\n<b>Inflateur (main gauche)</b>\n<color=#0A7A30><b>X</b> : gonfler, pour monter</color>\n<color=#B01510><b>Y</b> : purger, pour descendre</color>\n<size=88%>(lève l'inflateur à l'épaule pour purger)</size>\n\n<b>Ordinateur</b> : poignet droit    <b>A</b> : lampe\nVa à la ligne et descends le long du tombant.\nLe fil jaune mène à l'épave. À voir : l'arche au pied du tombant, la cheminée du plateau (lampe !). Remonte à 50 bar.",TextAlignmentOptions.TopLeft,new Color(.03f,.08f,.12f));

    // limite de la zone
    var nq=new MD(); nq.Add(new(-7,-7,0),Vector3.back,Color.white); nq.Add(new(7,-7,0),Vector3.back,Color.white); nq.Add(new(7,7,0),Vector3.back,Color.white); nq.Add(new(-7,7,0),Vector3.back,Color.white); nq.Tri(0,2,1); nq.Tri(0,3,2); var nm=Save(nq,"Filet"); var mNet=Mat("FiletLimite","Plongee/Filet");
    var lim=new GameObject("Limite de la zone"); var lb=lim.AddComponent<DiveBoundary>(); lb.diver=dc; lb.netX=GO("Filet x",lim.transform,nm,mNet,false).GetComponent<Renderer>(); lb.netZ=GO("Filet z",lim.transform,nm,mNet,false).GetComponent<Renderer>(); lb.notice=notice;

    // ---------- poissons ----------
    var fishT=GO("Poissons",world,null,null,false).transform; void School(string n,Mesh me,Vector3 c,int cnt,float size,Vector3 spread,float rad,float sp,int seed){ var f=GO(n,fishT,null,null,false); f.transform.position=c; var s=f.AddComponent<FishSchool>(); s.mesh=me; s.material=mFish; s.diver=camGo.transform; s.count=cnt; s.size=size; s.spread=spread; s.patrolRadius=rad; s.speed=sp; s.seed=seed; }
    var f1=Save(Fish(new(.95f,.45f,.10f),new(1,.72f,.35f),new(.95f,.95f,.95f),.42f,0),"Poisson_Anthias"); var f2=Save(Fish(new(.95f,.85f,.15f),new(1,1,.8f),new(.10f,.12f,.2f),.62f,2),"Poisson_Papillon"); var f3=Save(Fish(new(.25f,.38f,.5f),new(.85f,.9f,.92f),new(.6f,.7f,.75f),.30f,0),"Poisson_Argent"); var f4=Save(Fish(new(.32f,.24f,.18f),new(.62f,.5f,.36f),new(.2f,.15f,.12f),.45f,4),"Poisson_Merou");
    float Wx(float z)=>WallX(z); School("Anthias du tombant",f1,new(Wx(6)+3.2f,-12,6),90,.13f,new(1.8f,2.6f,4),2.2f,.4f,1); School("Poissons de l'arche",f3,new(ArchCX,ArchBase+1.5f,ArchZ0+ArchLen/2),40,.08f,new(.45f,.35f,1.7f),.8f,.25f,9); School("Anthias profonds",f1,new(Wx(-26)+3.2f,-16,-26),90,.13f,new(1.8f,2.2f,4),2.2f,.4f,2); School("Anthias du nord",f1,new(Wx(52)+3.2f,-13,52),80,.13f,new(1.8f,2.4f,4),2.2f,.4f,7); School("Papillons",f2,new(Wx(14)+3f,-17.2f,14),14,.2f,new(1.6f,.8f,3),2.5f,.35f,3); School("Banc argenté",f3,new(9,-11,14),170,.3f,new(4,1.8f,4),11,1.1f,4); School("Sars de l'épave",f3,new(17,-16.5f,50),60,.26f,new(3,1.2f,3),8,.6f,5); School("Mérous",f4,new(14,-18.4f,40),4,.95f,new(4,.6f,4),5,.3f,6);

    string mp=Gen+"/Maillages.asset"; AssetDatabase.DeleteAsset(mp); var holder=new Mesh{name="Maillages"}; AssetDatabase.CreateAsset(holder,mp); foreach(var m in meshes) AssetDatabase.AddObjectToAsset(m,mp); AssetDatabase.SaveAssets();
    string sp2=Root+"/Scenes/Plongee.unity"; EditorSceneManager.SaveScene(scene,sp2); EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(sp2,true)};
    string per=$"corail {branch[0].t.Count/3} gorgone {fans[0].t.Count/3} eponge {sponge[0].t.Count/3} cerveau {brain.t.Count/3} table {table[0].t.Count/3} herbe {grass[0].t.Count/3}";
    long tris=UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(f=>f.sharedMesh!=null).Sum(f=>(long)f.sharedMesh.triangles.Length/3); int rend=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length;
    return $"ok : {tris} triangles au total, {rend} renderers, {corals} coraux, {tufts} touffes, [{per}], fond a l'origine {H(0,0):0.0} m, depart ({startEye.x:0.0},{startEye.y:0.0},{startEye.z:0.0}) sol {startGround:0.0} cap {startLook.eulerAngles.y:0}, epave {H(WreckXZ.x,WreckXZ.y):0.0} m, arche x={ArchCX:0.0} base={ArchBase:0.0} passage libre={ArchClearance():0.00} m, cheminee entree=({ChimTop.x:0.0},{ChimTop.y:0.0},{ChimZ:0}) sortie=({ChimExit.x:0.0},{ChimExit.y:0.0})";
  }

  static void Driver(GameObject g,string p,string r,string t){ var d=g.AddComponent<TrackedPoseDriver>(); d.positionInput=new InputActionProperty(new InputAction("Position",InputActionType.Value,p,expectedControlType:"Vector3")); d.rotationInput=new InputActionProperty(new InputAction("Rotation",InputActionType.Value,r,expectedControlType:"Quaternion")); d.trackingStateInput=new InputActionProperty(new InputAction("Suivi",InputActionType.Value,t,expectedControlType:"Integer")); }
  static (Transform,Transform) Hand(Transform off,bool left,Material mat){ string s=left?"Left":"Right"; var h=new GameObject(left?"Main gauche":"Main droite"); h.transform.SetParent(off,false); h.transform.localPosition=new Vector3(left?-.2f:.2f,-.3f,.4f); string d=$"<XRController>{{{s}Hand}}"; Driver(h,d+"/devicePosition",d+"/deviceRotation",d+"/trackingState");
    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Samples/XR Hands/1.8.1/HandVisualizer/Models/{s}Hand.fbx"); var g=(GameObject)PrefabUtility.InstantiatePrefab(prefab); g.name="Gant"; g.transform.SetParent(h.transform,false); Vector3 back=left?Vector3.left:Vector3.right; var q=Quaternion.LookRotation(Vector3.down,back); g.transform.localRotation=q; g.transform.localPosition=q*new Vector3(0,.022f,.03f);
    foreach(var r in g.GetComponentsInChildren<SkinnedMeshRenderer>()){ r.sharedMaterial=mat; r.shadowCastingMode=ShadowCastingMode.Off; r.updateWhenOffscreen=true; } foreach(var a in g.GetComponentsInChildren<Animator>()) UnityEngine.Object.DestroyImmediate(a); return (h.transform,g.transform); }
  static ParticleSystem PS(string n,Transform p,Material m){ var g=new GameObject(n); g.transform.SetParent(p,false); var s=g.AddComponent<ParticleSystem>(); var r=g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial=m; r.shadowCastingMode=ShadowCastingMode.Off; r.maxParticleSize=.15f; return s; }
  static ParticleSystem Bubbles(Transform p,Material m){ var s=PS("Bulles",p,m); s.transform.localPosition=new(0,-.02f,0); var k=s.main; k.loop=false; k.playOnAwake=false; k.simulationSpace=ParticleSystemSimulationSpace.World; k.startLifetime=new ParticleSystem.MinMaxCurve(2.5f,4.5f); k.startSpeed=new ParticleSystem.MinMaxCurve(.15f,.6f); k.startSize=new ParticleSystem.MinMaxCurve(.01f,.055f); k.startColor=new Color(.85f,.97f,1,.75f); k.maxParticles=160; k.gravityModifier=-.035f; var e=s.emission; e.enabled=true; e.rateOverTime=0; var sh=s.shape; sh.shapeType=ParticleSystemShapeType.Box; sh.scale=new(.22f,.02f,.04f); var v=s.velocityOverLifetime; v.enabled=true; v.space=ParticleSystemSimulationSpace.World; v.x=new(0f,0f); v.z=new(0f,0f); v.y=new(.35f,.8f); var n=s.noise; n.enabled=true; n.strength=.25f; n.frequency=1.2f; n.quality=ParticleSystemNoiseQuality.Low; var z=s.sizeOverLifetime; z.enabled=true; z.size=new(1,AnimationCurve.Linear(0,.5f,1,1.5f)); return s; }
  static void Mist(Transform p,Material m){ var s=PS("Voiles de brume",p,m); var r=s.GetComponent<ParticleSystemRenderer>(); r.maxParticleSize=5; var k=s.main; k.simulationSpace=ParticleSystemSimulationSpace.World; k.startLifetime=new ParticleSystem.MinMaxCurve(14,22); k.startSpeed=0; k.startSize=new ParticleSystem.MinMaxCurve(8,14); k.startColor=new Color(1,1,1,.30f); k.maxParticles=26; k.prewarm=true; var e=s.emission; e.rateOverTime=1.35f; var sh=s.shape; sh.shapeType=ParticleSystemShapeType.Donut; sh.radius=13; sh.donutRadius=3.5f; sh.rotation=new(90,0,0); var v=s.velocityOverLifetime; v.enabled=true; v.space=ParticleSystemSimulationSpace.World; v.x=new(-.12f,.18f); v.y=new(-.03f,.05f); v.z=new(-.12f,.18f); var c=s.colorOverLifetime; c.enabled=true; var g=new Gradient(); g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.3f),new GradientAlphaKey(1,.7f),new GradientAlphaKey(0,1)}); c.color=g; }
  static void Snow(Transform p,Material m){ var s=PS("Particules en suspension",p,m); var k=s.main; k.simulationSpace=ParticleSystemSimulationSpace.World; k.startLifetime=new ParticleSystem.MinMaxCurve(6,10); k.startSpeed=0; k.startSize=new ParticleSystem.MinMaxCurve(.006f,.022f); k.startColor=new Color(.9f,1,.95f,.55f); k.maxParticles=350; k.prewarm=true; var e=s.emission; e.rateOverTime=42; var sh=s.shape; sh.shapeType=ParticleSystemShapeType.Box; sh.scale=new(11,7,11); var n=s.noise; n.enabled=true; n.strength=.06f; n.frequency=.3f; n.quality=ParticleSystemNoiseQuality.Low; var c=s.colorOverLifetime; c.enabled=true; var g=new Gradient(); g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.2f),new GradientAlphaKey(1,.8f),new GradientAlphaKey(0,1)}); c.color=g; }
}
