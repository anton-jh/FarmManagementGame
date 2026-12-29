using System.Runtime.CompilerServices;
// Everything green on a pixel follows the same rules: it catches light with its leaves, drinks and feeds with its roots,
// and spends what it gains. No potential yield, no loss percentages.
public enum Sp:byte{None,Wheat,Barley,Grass,Clover,Beet,WGrass,WBroad,Potato,Maize,Count}
public enum Lim{Free,Cold,Dry,Hungry,Wet,Count}
public struct Soil{public float Clay,Awc,Drain;public string Name;}
public struct Plant{ public Sp S; public float Count,Leaf,Mass,Res,N,Root,Part,Sink,Age; public int Start; } // Mass: green parts t/ha; Res: reserves t/ha; Part: grain or beet t/ha
[InlineArray(5)] public struct Plants{Plant _e;}
public struct Px{ public float W0,W1,W2,Tilth,C1,C2,Srf,Bur,BurN,N1,N2,WetD,Lodge,Dis,DisF,RSeed,RPlant,Take,SickS,SickP,Hum,Ph,Weak; public float Sg,Bg,Sb,Bb; public Plants P; }
public struct Bal{public double Rain,Et,Drain,Run,NIn,NHum,NFix,NOff,NLeach,NGas;}
public struct Data{ public float Eff,Rgr,Sla,Tall,MaxRoot,RootRate,TLo,THi,Na,Nb,Stem,Flower,Ripe,Seed0,Full; public float Big,Base,Up,Early; public bool Tender; public int Kind; /*1 grain 2 root 3 ley 4 weed*/ }
public static class M{
  public static readonly Data[] D=new Data[(int)Sp.Count];
  public static float GEm=.0082f,BSeed=.016f,BEm=.0028f,BDie=.0040f,DisRate=.60f,Wet=3f,Slug=.030f,Mult=.05f,Weak0=1.7f,Weak1=1.6f; public static float Blight=1.1f,TakeHarm=.50f,WetFrom=14,WetKill=.018f,KillG=.50f,SickHarm=1f,Stub=.7f; public static bool Resist=false; public static bool LogRes; public static bool Disease=true,LodgeOn=true; 
  static M(){
    D[(int)Sp.Wheat]=new(){Big=.034f,Kind=1,Eff=.0138f,Rgr=.112f,Sla=2.1f,Tall=.85f,MaxRoot=120,RootRate=1.0f,TLo=1,THi=13,Na=5.3f,Nb=.44f,Stem=230,Flower=930,Ripe=1820,Seed0=.00030f,Full=250};
    D[(int)Sp.Barley]=new(){Big=.032f,Kind=1,Eff=.0130f,Rgr=.165f,Sla=2.3f,Tall=.75f,MaxRoot=95,RootRate=1.3f,TLo=1,THi=13,Na=4.8f,Nb=.44f,Stem=400,Flower=850,Ripe=1620,Seed0=.00035f,Full=280};
    D[(int)Sp.Grass]=new(){Big=1,Kind=3,Eff=.0125f,Rgr=.150f,Sla=2.2f,Tall=.6f,MaxRoot=100,RootRate=.45f,TLo=3,THi=13,Na=4.2f,Nb=.33f,Seed0=.00006f,Full=900};
    D[(int)Sp.Clover]=new(){Big=1,Kind=3,Eff=.0115f,Rgr=.140f,Sla=2.5f,Tall=.45f,MaxRoot=100,RootRate=.55f,TLo=5,THi=16,Na=4.8f,Nb=.33f,Seed0=.00010f,Full=200};
    D[(int)Sp.Beet]=new(){Big=.62f,Kind=2,Eff=.0165f,Rgr=.190f,Sla=1.9f,Tall=.5f,MaxRoot=120,RootRate=1.2f,TLo=3,THi=14,Na=4.5f,Nb=.40f,Stem=600,Seed0=.0014f,Full=10};
    for(int i=0;i<D.Length;i++){D[i].Up=120;D[i].Early=330;}
    D[(int)Sp.Potato]=new(){Up=300,Early=0,Tender=true,Big=1.5f,Kind=2,Eff=.0146f,Rgr=.200f,Sla=2.6f,Tall=.6f,MaxRoot=75,RootRate=1.0f,TLo=5,THi=16,Na=5.0f,Nb=.45f,Stem=700,Ripe=2350,Seed0=.030f,Full=4};
    D[(int)Sp.Maize]=new(){Up=60,Early=230,Base=8,Tender=true,Big=.62f,Kind=1,Eff=.0180f,Rgr=.190f,Sla=2.0f,Tall=1.5f,MaxRoot=100,RootRate=1.3f,TLo=7,THi=19,Na=3.4f,Nb=.37f,Stem=260,Flower=680,Ripe=1190,Seed0=.0030f,Full=8};
    D[(int)Sp.WGrass]=new(){Big=.080f,Kind=4,Eff=.0130f,Rgr=.118f,Sla=2.1f,Tall=1.15f,MaxRoot=80,RootRate=.7f,TLo=1,THi=13,Na=5,Nb=.44f,Seed0=.00030f,Full=300};
    D[(int)Sp.WBroad]=new(){Big=.20f,Kind=4,Eff=.0130f,Rgr=.215f,Sla=2.4f,Tall=1.10f,MaxRoot=70,RootRate=.9f,TLo=3,THi=14,Na=5,Nb=.44f,Seed0=.00060f,Full=200};
  }
  public static float Sat(float x)=>x<0?0:x>1?1:x; public static float Ramp(float x,float a,float b)=>Sat((x-a)/(b-a));
  public static float Stage(in Plant p,Day[] D_,int i){ if(p.S==Sp.Wheat){ int sd=D_[p.Start].Doy; int sp=sd>200?p.Start+365-sd+60:sd<60?p.Start+60-sd:p.Start; if(i<sp)return -1; if(sp==p.Start)return D_[i].DD0-D_[p.Start].DD0-150; float aut=D_[sp].DD0-D_[p.Start].DD0; return D_[i].DD0-D_[sp].DD0-.10f*MathF.Max(-300,650-aut);} return p.S==Sp.Maize?D_[i].DD8-D_[p.Start].DD8:D_[i].DD0-D_[p.Start].DD0; }
  public static float NCrit(in Data c,float m)=>c.Na*(m<1.2f?MathF.Pow(1.2f,-c.Nb):MathF.Pow(m,-c.Nb))*10*m; // kg/ha
  public static Lim[]? Log; 
  public static void Step(ref Px p,in Soil s,Day[] W,int i,ref Bal b){
    ref readonly Day d=ref W[i]; float c0=s.Awc*50,c1=s.Awc*200,c2=s.Awc*950; int doy=d.Doy;
    // ---- light: who is tall and leafy gets it
    Span<float> sh=stackalloc float[5]; float tot=0,wsum=0; for(int k=0;k<5;k++){ref var q=ref p.P[k];if(q.S==0||q.Leaf<=0)continue;ref readonly Data c=ref D[(int)q.S];float up1=c.Kind==1?Ramp(Stage(q,W,i),0,c.Flower):c.Kind==2?Ramp(Stage(q,W,i),200,900):c.Kind==4?(doy>(q.S==Sp.WGrass?200:250)?0:Ramp(doy,85,160)):q.Mass/(q.Mass+2.5f); float h=.12f+c.Tall*up1;sh[k]=q.Leaf*h;wsum+=sh[k];tot+=q.Leaf;}
    float caught=1-MathF.Exp(-.55f*tot); if(p.Lodge>0)caught*=1-.45f*p.Lodge; if(wsum>0)for(int k=0;k<5;k++)sh[k]=sh[k]/wsum*caught;
    // ---- water
    b.Rain+=d.Rain; p.W0+=d.Rain; float o=MathF.Max(0,p.W0-c0);p.W0-=o;p.W1+=o;o=MathF.Max(0,p.W1-c1*1.38f);p.W1-=o;b.Run+=o;
    o=MathF.Max(0,p.W1-c1)*s.Drain*(1-.8f*p.C2)*(1-.75f*p.C1);float nm=p.N1*Sat(o/(c1+o))*.85f;p.W1-=o;p.W2+=o;p.N1-=nm;p.N2+=nm;
    o=MathF.Max(0,p.W2-c2)*.6f;nm=p.N2*Sat(o/(c2*.45f+o))*.85f;p.W2-=o;p.N2-=nm;b.Drain+=o;b.NLeach+=nm;
    float ev=MathF.Min(p.W0,d.Et*(1-caught)*(1-.5f*Sat(p.Srf/5))*Sat(p.W0/(.6f*c0)));p.W0-=ev;b.Et+=ev;
    float up=MathF.Min(p.W1*.03f,MathF.Max(0,c0-p.W0)*.15f)*Sat(p.W1/c1);p.W1-=up;p.W0+=up;
    float th0=p.W0/c0,th1=p.W1/c1; p.WetD=th1>1.2f?MathF.Min(60,p.WetD+1):p.WetD*.95f;
    // ---- soil
    if(d.Tmin<-1.5f&&d.T>-3&&th0>.55f){p.Tilth+=.014f*Sat(s.Clay*2.5f)*MathF.Max(0,.62f-p.Tilth);p.C1*=1-.012f*Sat(s.Clay*2.5f);}
    if(d.Rain>10&&caught<.5f)p.Tilth-=.012f*MathF.Max(0,p.Tilth-.35f); bool ley=p.P[1].S!=0&&p.P[0].S==0; p.Weak*=.9975f; p.C2*=1-(ley?.00018f:.00006f);p.C1*=1-(ley?.0008f:.0003f);
    float warm=Sat((d.T-1)/16),moist=Sat(p.W1/(.5f*c1)),hum=p.Hum*warm*moist;p.N1+=hum;b.NHum+=hum;
    float dec=p.Bur*.011f*warm*moist; if(dec>0){float nc=p.BurN/p.Bur,rel=dec*(nc-9f);if(rel<0){float t=MathF.Min(-rel,p.N1*.15f);p.N1-=t;p.BurN+=t;if(t<-rel)dec*=.35f;}else{p.BurN-=rel;p.N1+=rel;}p.Bur-=dec;if(p.Bur<.02f){p.N1+=p.BurN;p.BurN=0;p.Bur=0;}}
    dec=p.Srf*.0025f*warm;p.Srf-=dec;p.N1+=dec*5; if(th1>1.2f){float g0=p.N1*.012f*warm;p.N1-=g0;b.NGas+=g0;}
    // ---- weed seeds
    p.Sg*=1-.0038f;p.Bg*=1-.0038f;p.Sb*=1-BDie;p.Bb*=1-.0011f; p.Sg+=5f/365;p.Sb+=8f/365;
    float gm=Sat(th0*1.6f)*(1-.93f*caught)*Sat(d.T/9); 
    if(doy>225&&doy<335||doy>70&&doy<125){float e=p.Sg*GEm*(1.45f-Stub*Sat(p.Srf/4))*(doy<200?.05f:1-.9f*Ramp(doy,268,305))*gm;p.Sg-=e;{float n0=p.P[3].Count,ad=e*.55f;p.RPlant=(p.RPlant*n0+p.RSeed*ad)/(n0+ad+1e-6f);Weed(ref p.P[3],Sp.WGrass,ad,i);}} if(doy>80&&doy<170){float e=p.Sb*BEm*gm;p.Sb-=e;Weed(ref p.P[4],Sp.WBroad,e*.8f,i);}
    // ---- disease: splashes up in wet weather, thrives in dense and early crops
    ref var mn=ref p.P[0]; if(Disease&&mn.S==Sp.Wheat){ if(p.DisF>0)p.DisF-=1; float wetd=Sat((d.Rain-1)/7); float gr=DisRate*wetd*Sat((d.T-3)/9)*Sat(mn.Leaf/3f)*(p.DisF>0?.15f:1); p.Dis+=gr*p.Dis*(1-p.Dis); if(doy>250||doy<60)p.Dis=MathF.Min(1,p.Dis+.00030f*wetd*Sat(d.T/7)*Sat(mn.Leaf/1.0f)); }
    if(Disease&&mn.S==Sp.Potato){ if(p.DisF>0)p.DisF-=1; float wetd=Sat((d.Rain-1)/6),wm=Ramp(d.T,8,14); if(mn.Leaf>.3f){ p.Dis+=Blight*wetd*wm*Sat(mn.Leaf/2.5f)*(p.DisF>0?.05f:1)*p.Dis*(1-p.Dis); if(doy>165)p.Dis=MathF.Min(1,p.Dis+.0004f*wetd*wm*(p.DisF>0?.15f:1)); } }
    p.SickS=mn.S==Sp.Beet?p.SickS+.0100f*p.SickS*(1-p.SickS)*Sat((d.T-3)/9):MathF.Max(.005f,p.SickS*(1-.00115f)); p.SickP=mn.S==Sp.Potato?p.SickP+.0135f*p.SickP*(1-p.SickP)*Sat((d.T-3)/9):MathF.Max(.005f,p.SickP*(1-.0010f));
    if(mn.S==Sp.Wheat||mn.S==Sp.Barley)p.Take+=(mn.S==Sp.Wheat?.0125f:.0085f)*p.Take*(1-p.Take)*Sat((d.T-2)/9)*Sat(p.W1/(.7f*c1)); else p.Take=MathF.Max(.02f,p.Take*(1-.0042f*Sat(d.T/9)));
    // ---- plants
    bool k0=p.P[0].S!=0;
    for(int k=0;k<5;k++){ ref var q=ref p.P[k]; if(q.S==0)continue; ref readonly Data c=ref D[(int)q.S];
      float st=Stage(q,W,i); float fT=Ramp(d.T,c.TLo,c.THi); float dT=MathF.Max(0,d.T-c.Base); q.Age+=dT;
      if(q.Leaf<=0){ if(q.Mass==0&&k<3)q.Count*=1-(.005f+.012f*Sat((p.WetD-3)/10))*(c.Tender?.25f:1); if(q.Mass==0&&q.Age>(k==0||k>2?c.Up:170)){q.Leaf=q.Count*c.Seed0;q.Mass=q.Leaf/c.Sla;q.Root=5;} else if(q.Mass>0&&c.Kind==3){} else continue; }
      float deep=25+(c.MaxRoot-25)*(1-.95f*Pan(p.C2)); if(d.T>2&&q.Root<deep)q.Root=MathF.Min(deep,q.Root+c.RootRate*Sat(d.T/10)*(1-.7f*p.C1)*(p.WetD>10?.4f:1));
      float reach=Sat((q.Root-25)/95),top=Sat(q.Root/20); float sick=(q.S==Sp.Wheat||q.S==Sp.Barley?1-TakeHarm*(q.S==Sp.Barley?.5f:1)*p.Take:q.S==Sp.Beet?1-SickHarm*.5f*p.SickS:q.S==Sp.Potato?1-SickHarm*.6f*p.SickP:1)*(1-Acid(q.S)*Sat((6.3f-p.Ph)/1.2f)-.12f*Sat((p.Ph-7.1f)/.6f)); 
      // drink
      float share=caught>0?sh[k]/caught:0, need=d.Et*1.1f*sh[k],av=.075f*(1-.62f*p.C1)*(p.W1*top+D2(p.W2,c2,reach)+p.W0*.5f)*MathF.Min(1,share*1.15f+.02f)*sick; float sup=need<1e-4f?1:Sat(av/need); float use=need*sup,ft=p.W1*top/(p.W1*top+D2(p.W2,c2,reach)+.01f);use=MathF.Min(use,p.W1*ft+p.W2*(1-ft)); float u1=MathF.Min(p.W1,use*ft),u2=MathF.Min(p.W2,use-u1);p.W1-=u1;p.W2-=u2;b.Et+=u1+u2;
      // feed
      float crit=NCrit(c,q.Mass+(c.Kind==3?.5f:0)); float want=MathF.Max(0,1.25f*crit-q.N); float pull=(.35f+.65f*sup)*Sat(d.T/7)*MathF.Min(1,share*1.2f+.05f)*sick;
      if(q.S==Sp.Clover){ float fx=MathF.Min(want*.85f,2.8f*Sat(q.Leaf/2)*sup*Sat((d.T-5)/9));q.N+=fx;b.NFix+=fx;want-=fx;want*=.4f; }
      float a1=p.N1*.10f*top*pull,a2=p.N2*.05f*reach*pull,tk=MathF.Min(want,a1+a2); if(a1+a2>1e-5f){p.N1-=tk*a1/(a1+a2);p.N2-=tk*a2/(a1+a2);q.N+=tk;} float nni=crit>0?q.N/crit:1;
      // grow
      float air=1-.75f*Ramp(p.WetD,6,40)*Sat(d.T/8); float feed=MathF.Min(1,.25f+.75f*nni); float worst=MathF.Min(MathF.Min(sup,air),feed);
      if(k==0&&Log!=null)Log[i]=fT<.35f?Lim.Cold:worst>.93f?Lim.Free:worst==sup?Lim.Dry:worst==air?Lim.Wet:Lim.Hungry;
      float g=d.Rs*c.Eff*sh[k]*fT*worst;
      bool grain=c.Kind==1; float fl=c.Flower,rp=c.Ripe; 
      if(grain&&st>rp){g=0;}
      bool gr=q.S==Sp.WGrass; if(c.Kind==4&&doy>(gr?200:225)&&doy<250){g=0;}
      // leaves want to grow with warmth; what the plant can afford decides, and one plant only gets so big
      float dl0;      float leafy=grain?1-Ramp(st,c.Stem+100,fl):c.Kind==4?1-Ramp(doy>(gr?225:250)?0:doy,gr?130:165,gr?180:220):1; float dl=q.Leaf/(1+.30f*q.Leaf)*c.Rgr*fT*MathF.Min(1,nni)*MathF.Min(1,.3f+.7f*sup)*air*leafy*Sat((c.Kind==2?5.5f-tot:7.2f-tot)/2.5f); float toRoot=c.Kind==2?Ramp(st,c.Stem-250,c.Stem+(q.S==Sp.Potato?350:700))*.92f:0; 
      float sla=c.Sla*(1.45f-.45f*Sat(q.Leaf/2)); dl0=Sat((1-q.Leaf/(q.Count*c.Big+1e-6f))*2.5f); float store=q.Res*.06f*(c.Kind==3?Sat((2.5f-q.Leaf)/2f):0)*fT; q.Res-=store; float pay=g*(.95f-.25f*Sat(q.Leaf/3))*(1-.85f*toRoot)+store; if(c.Kind==3&&q.Leaf<.3f&&fT>0)dl=MathF.Max(dl,store*sla); dl=MathF.Min(dl,pay*sla)*dl0; float spent=dl/sla; q.Leaf+=dl; q.Mass+=spent; float left=g+store-spent; if(left<0)left=0;
      if(grain&&st>fl-c.Early&&st<fl)q.Sink+=g*(q.S==Sp.Barley?1.75f:q.S==Sp.Maize?1.35f:1.85f); // ears are built just before flowering
      if(grain&&st>=fl&&st<rp){ float dem=q.Sink*dT/(rp-fl)*1.25f; dem=MathF.Min(dem,q.Sink-q.Part); float mv=MathF.Min(dem,left);q.Part+=mv;left-=mv; float r=MathF.Min(MathF.Min(dem-mv,q.Res*.05f),q.Res);q.Part+=r;q.Res-=r; q.Res+=left*.5f;q.Mass+=left*.5f; }
      else if(c.Kind==2){ q.Part+=left*MathF.Max(toRoot,.1f);q.Mass+=left*(1-MathF.Max(toRoot,.1f)); }
      else if(c.Kind==3){ float r=doy>215?.50f:.16f; r*=Sat((3.2f-q.Res)/1.5f); q.Res+=left*r;q.Mass+=left*(1-r); }
      else { float r=grain&&st>c.Stem?.30f:.12f;q.Res+=left*r;q.Mass+=left*(1-r); }
      if(c.Kind==3){ float live=(q.Mass+q.Res)*.011f*Sat(d.T/20); if(g<live&&q.Mass+q.Res>1e-6f){float f=MathF.Min(.03f,(live-g)/(q.Mass+q.Res));if(k0){q.Count*=1-f;q.Res*=1-f;} else q.Res=MathF.Max(0,q.Res-.30f*(live-g));} }
      // leaves die: shade, age, thirst, hunger, disease, cold
      float die=.0025f*fT+.022f*Sat((tot-5)/3)+.045f*(1-sup)*(1-sup)+.018f*Sat(1-nni)*fT; if(grain&&st>fl)die+=dT*890f/(rp-fl)*(.00035f+.0040f*Ramp(st,fl+(rp-fl)*.4f,rp)*(q.S==Sp.Maize?.5f:1)*(1.25f-.45f*MathF.Min(1.2f,nni))); if(q.S==Sp.Wheat)die+=.13f*p.Dis*p.Dis; if(gr&&doy>165&&doy<240||q.S==Sp.WBroad&&doy>205)die+=.06f; if(c.Kind==2)die+=.004f*fT+.03f*Ramp(-d.Tmin,3,9); if(q.S==Sp.Potato)die+=.09f*Ramp(st,c.Ripe-650,c.Ripe)+.30f*p.Dis*p.Dis; if(c.Tender)die+=.5f*Ramp(-d.Tmin,.8f,3f);
      float cold=-d.Tmin-(q.Leaf>1.6f&&k==0?4:8); if(cold>0&&doy>300|cold>0&&doy<80){die+=.012f*cold; if(k==0)q.Count*=1-.004f*cold*Sat(q.Leaf/1.5f);}
      if(p.WetD>WetFrom&&q.Leaf<1.2f&&k<3)q.Count*=1-WetKill;
      if(k==0&&q.S==Sp.Wheat&&doy>255&&doy<335&&q.Leaf<.45f)q.Count*=1-Slug*Sat(th0-.6f)*Sat(d.T/9)*Sat((p.Srf-.8f)/3.5f)*Sat((.75f-p.Tilth)/.35f);
      float lost=q.Leaf*MathF.Min(.5f,die); q.Leaf-=lost; float fall=lost/c.Sla*.5f*(grain&&st>fl?0:1); fall=MathF.Min(fall,q.Mass*.5f); if(fall>0){float fn=q.N*fall/(q.Mass+.01f)*.6f;q.Mass-=fall;q.N-=fn;p.Srf+=fall;p.N1+=MathF.Max(0,fn-fall*5)+0;float bal=fn-fall*5;if(bal<0){b.NHum-=bal;}}
      if(gr&&doy==215||q.S==Sp.WBroad&&doy==243)Shed(ref p,k);
      if(c.Kind==3&&doy==330){ float weak=Sat((Weak0-q.Res)/Weak1); if(LogRes)Console.Write($"[{q.S} res {q.Res:0.0} weak {weak:0.00}]"); q.Count*=(q.S==Sp.Clover?.80f:.955f)*(1-(q.S==Sp.Clover?.12f:.30f)*weak); float dn=q.Mass>.6f?1-.6f/q.Mass:0; float m0=q.Mass*dn,nn=q.N*dn;q.Mass-=m0;q.N-=nn;p.Bur+=m0;p.BurN+=nn;q.Leaf*=(1-dn*.8f)*(1-(q.S==Sp.Clover?.2f:.8f)*weak);q.Res*=.75f; }
      if(c.Kind==3){ float room=q.Count/c.Full; q.Count+=.0012f*q.Count*Sat(1-room)*fT; q.Leaf=MathF.Min(q.Leaf,8*MathF.Min(1,room*1.35f)); }
    }
    // ---- a heavy, lush crop goes down in rain
    if(LodgeOn&&(mn.S==Sp.Wheat||mn.S==Sp.Barley)){ float st=Stage(mn,W,i); if(st>D[(int)mn.S].Flower-100&&d.Rain>8){ float lush=(mn.Mass+mn.Res+1.3f*mn.Part)*(1+.0009f*(mn.Count-250))*(.75f+.25f*MathF.Min(1.3f,mn.N/(NCrit(D[(int)mn.S],mn.Mass+mn.Part)+1))); p.Lodge+=(1-p.Lodge)*Sat((lush-15.5f)/9f)*Sat((d.Rain-8)/22f)*1.0f; } }
  }
  public static void AddWeed(ref Px p,int k,Sp s,float c,int i)=>Weed(ref p.P[k],s,c,i);
  static void Weed(ref Plant q,Sp s,float e,int i){ if(e<=0)return; ref readonly Data c=ref D[(int)s]; if(q.S==0){q=default;q.S=s;q.Start=i;q.Root=5;} q.Count+=e; float l=e*c.Seed0;q.Leaf+=l;q.Mass+=l/c.Sla; }
  static float Acid(Sp s)=>s switch{Sp.Wheat=>.38f,Sp.Barley=>.62f,Sp.Beet=>.75f,Sp.Clover=>.7f,Sp.Grass=>.25f,Sp.Potato=>.2f,Sp.Maize=>.45f,_=>.1f};
  static float Pan(float c)=>Sat((c-.12f)/.75f);
  static float D2(float w,float cap,float reach)=>MathF.Max(0,w-(1-reach)*cap*.97f);
  public static void Shed(ref Px p,int k){ ref var q=ref p.P[k]; if(q.S==0)return; float seeds=(q.Mass+q.Res)*(q.S==Sp.WGrass?9000:12000); if(q.S==Sp.WGrass){float add=seeds*Mult;p.RSeed=(p.RSeed*p.Sg+p.RPlant*add)/(p.Sg+add+1e-3f);p.Sg+=add;}else p.Sb+=seeds*BSeed; p.Srf+=q.Mass+q.Res;float rn=(q.Mass+q.Res)*5;p.N1+=MathF.Max(0,q.N-rn);if(q.N<rn)Extra+=rn-q.N; q=default; }
  public static double Extra; // nitrogen added where dead matter holds less than the store assumes
  public static void KillWeeds(ref Px p,int k,float share){ ref var q=ref p.P[k]; if(q.S==0)return; float m=(q.Mass+q.Res)*share;p.Srf+=m;float n=q.N*share;p.N1+=MathF.Max(0,n-m*5);if(n<m*5)Extra+=m*5-n; q.Count*=1-share;q.Leaf*=1-share;q.Mass*=1-share;q.Res*=1-share;q.N*=1-share; if(q.Leaf<1e-6f)q=default; }
  // a spray kills small weeds well and big ones badly; resistant plants survive
  public static void SprayWeeds(ref Px p){ for(int k=3;k<5;k++){ref var q=ref p.P[k];if(q.S==0||q.Count<=0)continue;float size=q.Mass/q.Count;float kill=.95f*(1-.6f*Sat((size-.0010f)/.0140f));if(k==3)kill*=KillG/.95f; float r=k==3&&Resist?p.RPlant:0;KillWeeds(ref p,k,kill*(1-r));if(k==3)p.RPlant=Sat(r/(r+(1-r)*(1-kill)+1e-6f));} }
  public struct Tool{public float Lo,Hi,Turn,Target,Rate,Loos1,Loos2,Bury,Mix,Inv,Kill,Smear,KillCrop;}
  public static readonly Tool Plough=new(){Lo=.45f,Hi=.95f,Turn=1,Target=.25f,Rate=.3f,Loos1=.85f,Bury=.95f,Inv=.95f,Kill=.98f,Smear=.9f,KillCrop=1};
  public static readonly Tool Cult=new(){Lo=.35f,Hi=.95f,Turn=.4f,Target=.45f,Rate=.5f,Loos1=.25f,Bury=.4f,Mix=.15f,Kill=.85f,Smear=.5f,KillCrop=.9f};
  public static readonly Tool Subs=new(){Lo=0,Hi=.70f,Turn=0,Target=0,Rate=0,Loos1=.3f,Loos2=.70f,Smear=.9f};
  public static readonly Tool Harrow=new(){Lo=.35f,Hi=.95f,Turn=.1f,Target=.66f,Rate=.75f,Loos1=.05f,Bury=.2f,Mix=.05f,Kill=.93f,Smear=.6f,KillCrop=.6f};
  static float Trap(float x,float lo,float hi)=>Sat((x-(lo-.2f))/.2f)*Sat((hi+.2f-x)/.2f);
  public static void Till(ref Px p,in Soil s,in Tool t){
    float c0=s.Awc*50,c1=s.Awc*200,th=(p.W0+p.W1)/(c0+c1),e=Trap(th,t.Lo,t.Hi),x=Sat((th-t.Hi)/.35f)*t.Smear,cl=Sat(s.Clay*2.2f),raw=.52f-.40f*cl;
    p.Tilth+=(raw-p.Tilth)*t.Turn;if(p.Tilth<t.Target)p.Tilth+=(t.Target-p.Tilth)*t.Rate*e*(1-.5f*cl);p.Tilth*=1-MathF.Min(.9f,.6f*Wet)*x*(.4f+.6f*cl);p.C1=Sat(p.C1*(1-t.Loos1*(.2f+.8f*e))+.34f*Wet*x);
    if(t.Loos2>0){p.C2*=1-t.Loos2*Trap(p.W2/(s.Awc*950),t.Lo,t.Hi);p.Weak=1;}
    for(int k=1;k<3;k++){ref var q=ref p.P[k];if(q.S==0||t.KillCrop==0)continue;float m=q.Mass+q.Res+(k==1?2.0f:.4f)*0;p.Bur+=m*t.KillCrop;p.BurN+=q.N*t.KillCrop;float r=1-t.KillCrop;q.Mass*=r;q.Res*=r;q.N*=r;q.Leaf*=r;q.Count*=r;if(r<.15f){p.BurN+=q.N;p.Bur+=q.Mass+q.Res;q=default;}}
    KillWeeds(ref p,3,t.Kill);KillWeeds(ref p,4,t.Kill);
    if(t.Inv>.5f)p.C2+=(1-p.C2)*.022f*S(p.W1/c1,.75f,1.05f); float bu=p.Srf*t.Bury;p.Srf-=bu;p.Bur+=bu;p.BurN+=bu*5; float a=p.Sg,bq=p.Bg;p.Sg=a-a*t.Inv+bq*t.Inv*.25f-a*t.Mix+bq*t.Mix*.1f;p.Bg=a+bq-p.Sg;a=p.Sb;bq=p.Bb;p.Sb=a-a*t.Inv+bq*t.Inv*.25f-a*t.Mix+bq*t.Mix*.1f;p.Bb=a+bq-p.Sb; }
  static float S(float x,float a,float b){x=Sat((x-a)/(b-a));return x*x*(3-2*x);}
  public static void Wheel(ref Px p,in Soil s,float load,float press,float share){ float w1=.08f+.92f*S(p.W1/(s.Awc*200),.6f,1.1f),w2=.08f+.92f*S(p.W2/(s.Awc*950),.6f,1f);p.C1+=(1-p.C1)*.45f*press*w1*share;for(int k=1;k<3;k++)p.P[k].Count*=1-.06f*share*w1;float x=MathF.Max(0,(load-3)/5);p.C2+=(1-p.C2)*.09f*(1+2.5f*p.Weak)*x*MathF.Sqrt(x)*w2*share; }
  public static float Emergence(in Px p,in Soil s,float e){float q=1-Sat(MathF.Abs(p.Tilth-.6f)-.1f)*1.7f;return e*Sat(q)*(.45f+.55f*Sat(p.W0/(.45f*s.Awc*50)))*(1-.12f*Sat(p.Srf/5));}
  public static void Sow(ref Px p,int slot,Sp sp,float rate,int i,in Soil s,float e){ p.P[slot]=new Plant{S=sp,Count=rate*Emergence(p,s,e),Start=i}; if(slot==0){p.Lodge=0;p.Dis=.002f;p.DisF=0;} }
  public static float Harvest(ref Px p,ref Bal b,bool chop){ ref var q=ref p.P[0]; float lossS=.03f+.22f*p.Lodge; float g=q.Part*(1-lossS); float straw=q.Mass+q.Res; float gn=MathF.Min(q.N*.76f,q.Part*22f); float off=gn*(1-lossS); b.NOff+=off; float rest=q.N-off; float keep=chop?straw+q.Part*lossS:1f; float n5=keep*5; if(rest<n5){b.NHum+=n5-rest;rest=n5;} p.Srf+=keep; float ex=rest-n5; if(!chop){float bn=MathF.Min(ex,(straw-1)*5);b.NOff+=bn;ex-=bn;} p.N1+=ex; q=default; p.Lodge=0;p.Dis=0; return g/.86f; } // at 14% moisture
  public static float Lift(ref Px p,ref Bal b,float loss){ ref var q=ref p.P[0]; float y=q.Part*(1-loss); float off=MathF.Min(q.N*(q.S==Sp.Potato?.75f:.5f),y*(q.S==Sp.Potato?14f:8f)); bool pot=q.S==Sp.Potato;b.NOff+=off;float m=q.Mass+q.Res+q.Part*loss;p.Bur+=m;p.BurN+=q.N-off;q=default;p.Dis=0;return y/(pot?.215f:.23f); }
  public static float Chop(ref Px p,ref Bal b){ ref var q=ref p.P[0]; float m=q.Mass+q.Res+q.Part,keep=MathF.Min(m,.8f),y=(m-keep)*.95f; float n=q.N*(1-keep/m); b.NOff+=n; float rest=q.N-n,rn=(keep+(m-keep)*.05f)*5; p.Srf+=keep+(m-keep)*.05f; if(rest<rn){b.NHum+=rn-rest;rest=rn;} p.N1+=rest-rn; q=default; return y; }
  public static float Cut(ref Px p,ref Bal b,float loss=.10f){ float y=0; for(int k=1;k<3;k++){ref var q=ref p.P[k];if(q.S==0)continue;float m=MathF.Max(0,q.Mass-.55f);float f=m/(q.Mass+.001f);float n=q.N*f;q.Mass-=m;q.N-=n;q.Leaf*=1-f*.93f;y+=m*(1-loss);b.NOff+=n*(1-loss);p.N1+=n*loss;p.Bur+=m*loss*0;} for(int k=3;k<5;k++)KillWeeds(ref p,k,.6f); return y; }
}
