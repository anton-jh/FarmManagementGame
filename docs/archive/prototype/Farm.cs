using static M;
// Habits for one kind of soil, plus which details the player looks at. Looking at nothing means the same thing on the same dates every year.
public record Plan{
  public string Rot="WWB"; public int Drill=262,PloughEvery=1,SubEvery=0,FungDay=150,Fung2=0; public float NW=130,NAfterBeet=130,NB=90; public bool HerbA=true,HerbS=true,HerbB=true;
  public bool aGround,aLate,aTill,aSub,aHerb,aFung,aN,aCrop;
  public float PloughAt=10,SprayAt=8,Spots=.08f,GoalN=190,Pan=.25f,SwapWeeds=80,SwapSick=.6f,LimeAt=5.9f,ResowAt=90; public int Late=8,LimeEvery=0; public bool aLime,aResow,aUse,Whole=true; public float SickAt=.25f,RowAt=.6f,AcidAt=5.6f,BroadAt=9,Trash=5f; public int LastW=296;
  public override string ToString()=>$"{Rot} drill {Drill} plough/{PloughEvery} subsoil/{SubEvery} fung {FungDay}{(Fung2>0?"x2":"")} N {NW:0}/{NAfterBeet:0}/{NB:0} spray {(HerbA?"A":"-")}{(HerbS?"S":"-")}{(HerbB?"B":"-")} looks:{(aGround?" ground":"")}{(aLate?$" late+{Late}":"")}{(aTill?$" plough>{PloughAt:0}":"")}{(aSub?$" pan>{Pan:0.00}":"")}{(aHerb?$" weeds>{SprayAt:0}":"")}{(aFung?$" spots>{Spots:0.00}":"")}{(aN?$" N{GoalN:0}":"")}{(aCrop?$" crop>{SwapWeeds:0},{SwapSick:0.00}":"")}{(aLime?$" pH<{LimeAt:0.0}":$" lime/{LimeEvery}")}{(aResow?$" stand<{ResowAt:0}":"")}{(aUse?" maize by ripeness":Whole?"":" maize for grain")}";
}
public static class Farm{ public static int JobDays=4; public static float Rough=1,Seeds0=1500; // 1 = fields that start in more varied condition
  public static readonly string[] Looks={"wet ground","late drilling where weedy","when to plough","where to subsoil","weeds before spraying","leaf spots","nitrogen","changing crop","acid ground","thin stands","chop or thresh maize"}; public const int NL=11;
  public static bool Get(Plan p,int k)=>k switch{0=>p.aGround,1=>p.aLate,2=>p.aTill,3=>p.aSub,4=>p.aHerb,5=>p.aFung,6=>p.aN,7=>p.aCrop,8=>p.aLime,9=>p.aResow,_=>p.aUse};
  public static Plan Set(Plan p,int k,bool v)=>k switch{0=>p with{aGround=v},1=>p with{aLate=v},2=>p with{aTill=v},3=>p with{aSub=v},4=>p with{aHerb=v},5=>p with{aFung=v},6=>p with{aN=v},7=>p with{aCrop=v},8=>p with{aLime=v},9=>p with{aResow=v},_=>p with{aUse=v}};
  static readonly Soil[] Kinds={new Soil{Name="clay",Clay=.42f,Awc=.165f,Drain=.35f},new Soil{Name="loam",Clay=.18f,Awc=.155f,Drain=.65f},new Soil{Name="sand",Clay=.05f,Awc=.085f,Drain=1f}};
  public const double CPlough=.45,CCult=.17,CDrill=.22,CSub=.45,CLime=.80,CHerb=.26,CFung=.27,CN=.006,CPass=.03,CTest=.02,BeetPrice=.185,BeetCost=3.2,BarleyPrice=1.0,PotPrice=.48,PotCost=7.0,CBlight=.17,MaizePrice=1.12,WholePrice=.68,MaizeSeed=.75,CChop=1.1,DryPoint=.008;
  sealed class F{public Sim X=null!;public int K,Idx,Yr,Phase,Prim;public char Crop,Last='W';public float Grass,Sick;public bool f1,f2,ha,hs,fu,fu2,sub,lime,Dec,Grain;public int Sp,Next; public bool Pl;}
  static float U(int seed,int f,int k){uint h=(uint)(seed*73856093^f*19349663^k*83492791);h^=h>>13;h*=0x5bd1e995;h^=h>>15;h*=0x27d4eb2d;h^=h>>13;return (h&0xffffff)/16777216f;}
  public static double Run(Plan[] ps,int years,int seed,double[]? info=null,double[]? byYear=null,int single=-1,Func<int,Plan>? yearPlan=null,double[]? signs=null,int testYear=-1){
    int nf=single<0?8:1; int[] mix=single<0?new[]{0,1,2,0,1,2,0,1}:new[]{single}; var fs=new F[nf]; var D=new Weather(years+5,seed).D;
    for(int j=0;j<nf;j++){ var x=new Sim(Kinds[mix[j]],D); ref var P=ref x.P; P.C2=.05f+(.45f+.45f*Rough)*U(seed,j,1)*U(seed,j,2);P.Sg=20+Seeds0*U(seed,j,3)*U(seed,j,4)*U(seed,j,5);P.Bg=P.Sg;P.Sb=100+900*U(seed,j,6);P.Bb=P.Sb;P.Take=.03f+.3f*U(seed,j,7);P.N1=15+50*U(seed,j,8);P.Hum=.22f-.08f*Rough+(.62f+.28f*Rough)*U(seed,j,10);P.Ph=5.3f-.5f*Rough+(1.9f+.5f*Rough)*U(seed,j,11);P.SickS=.005f+.35f*U(seed,j,12)*U(seed,j,13);P.SickP=.005f+.35f*U(seed,j,14)*U(seed,j,15);P.RSeed=P.RPlant=.002f+.03f*U(seed,j,9);var r0=(yearPlan!=null?yearPlan(0):ps[mix[j]]).Rot;fs[j]=new F{Grass=P.Sg*.02f,X=x,K=mix[j],Idx=j,Crop=r0[j%r0.Length],Yr=j}; }
    double m=0; int day=212,end=212+365*years; var order=fs.OrderBy(f=>f.K).ToArray(); int busy=0;
    while(day<end){ day++; foreach(var f in fs)f.X.To(day); int doy=D[day].Doy; bool dry=D[day].Rain<1.5f; int cap=day>=busy?1:0; double m0=m; var ord=order; if(cap>0&&order.Any(f=>(yearPlan!=null?yearPlan((day-212)/365):ps[f.K]).aLate))ord=order.OrderBy(f=>f.Grass>2?1:0).ThenBy(f=>f.K).ToArray();
      foreach(var f in ord){ if(cap<=0&&busy<=day)busy=day+JobDays; int yi=(day-212)/365; var p=yearPlan!=null?yearPlan(yi):ps[f.K]; if(signs!=null&&yi==testYear){ref var Z=ref f.X.P;if(doy==213){signs[0]=f.Grass;signs[1]=Z.C2;signs[2]=f.Sick;signs[3]=Z.C1;}if(doy==262)signs[4]=th0(f);if(doy==75)signs[5]=Z.N1+.6*Z.N2;if(doy==95){signs[6]=Z.P[3].Count;signs[7]=Z.P[4].Count;}if(doy==145)signs[8]=Z.Dis;if(doy==320)signs[9]=Z.P[3].Count;if(doy==213){signs[10]=Z.Ph;signs[11]=Z.Hum;}if(doy==80)signs[12]=Z.P[0].Count;if(doy==240)signs[13]=Z.Srf;if(doy==213){signs[14]=Z.SickP;signs[15]=Z.SickS;}if(doy==244)signs[16]=Z.P[0].S==Sp.Maize?Stage(Z.P[0],D,day):0;} ref var P=ref f.X.P; var S=f.X.S; float th=f.X.Th; bool stands=P.P[0].S!=0; char c=f.Crop; bool G(float lim)=>!p.aGround||th<lim;
        if(!stands){
          if(f.Phase==0&&!f.sub&&doy>=215&&doy<275&&cap>0&&dry){ bool go=p.aSub?P.C2>p.Pan&&P.W2/(S.Awc*950)<.72f:p.SubEvery>0&&f.Yr%p.SubEvery==0; if(go){Till(ref P,S,Subs);m-=CSub;f.sub=true;cap--;continue;} }
          if(cap>0&&!f.lime&&doy>=213&&doy<300&&dry){bool go=p.aLime?P.Ph<p.LimeAt:p.LimeEvery>0&&f.Yr%p.LimeEvery==0;if(go){P.Ph+=.7f*(1-.35f*S.Clay/.42f);m-=CLime;f.lime=true;cap--;if(info!=null)info[14]++;continue;}}
          if(cap<=0)continue;
          bool plough=p.aTill?c=='S'||c=='P'||f.Grass>p.PloughAt||P.C1>.45f||P.Srf>p.Trash:p.PloughEvery>0&&f.Yr%p.PloughEvery==0;
          if(c=='W'){ int from=p.Drill+(p.aLate&&f.Grass>p.PloughAt?p.Late:0);
            if(cap<=0)continue; if(f.Phase==0&&doy>=(p.aLate&&f.Grass>2?from-32:from-14)&&doy<320&&dry&&(G(.98f)||doy>from+20)){Prim(f,plough);cap--;}
            else if(f.Phase==1&&doy>=from&&doy<325&&day>f.Prim&&dry&&(G(.98f)||doy>from+30)){Drill(f,Sp.Wheat,350,.83f);cap--;}
            else if(doy>=325||doy<60&&doy>1||p.aCrop&&doy>=p.LastW&&th>1.02f){ f.Crop=Spring(f,p);if(info!=null)info[9]++; } }
          else if(f.Phase==0&&doy>=290&&doy<366&&dry&&(G(1.0f)||doy>335)){Prim(f,plough);cap--;}
          else if(c=='B'&&doy>=84&&doy<140){ if(dry&&(doy>=90&&G(.93f)||doy>112)){ if(f.Phase==0)Prim(f,false);float n=p.NB; if(p.aN)n=Math.Clamp(p.GoalN*.8f-(P.N1+.6f*P.N2)*.8f-P.Hum*60,20,140);Put(f,n);Drill(f,Sp.Barley,350,.85f);cap--; } }
          else if(c=='S'&&doy>=94&&doy<140){ if(dry&&(doy>=100&&G(.93f)||doy>118)){ if(f.Phase==0)Prim(f,false);Put(f,p.aN?Math.Clamp(180-(P.N1+.6f*P.N2)*.8f-P.Hum*60,20,150):110);Drill(f,Sp.Beet,11.5f,.85f);m-=BeetCost-.5;cap--; } }
          else if(c=='M'&&doy>=112&&doy<160){ if(dry&&(doy>=118&&G(.95f)&&D[day].T>8||doy>132)){ if(f.Phase==0)Prim(f,false);Put(f,p.aN?Math.Clamp(200-(P.N1+.6f*P.N2)*.8f-P.Hum*90,20,160):120);Drill(f,Sp.Maize,9f,.93f);m-=MaizeSeed;cap--; } }
          else if(c=='P'&&doy>=104&&doy<150){ if(dry&&(doy>=108&&G(.90f)||doy>128)){ if(f.Phase==0)Prim(f,false);Put(f,p.aN?Math.Clamp(200-(P.N1+.6f*P.N2)*.8f-P.Hum*80,20,170):130);Drill(f,Sp.Potato,4.5f,.95f);m-=PotCost;cap--; } }
          continue; }
        float grass=P.P[3].Count,broad=P.P[4].Count; if(doy==186){f.Grass=c=='W'?grass:Math.Max(grass,f.Grass*(f.Pl?.35f:.7f));f.Sick=c=='W'||c=='B'?P.Take:0;}
        if(c=='W'&&p.aResow&&doy>=80&&doy<=100&&dry&&P.P[0].Count<p.ResowAt){Till(ref P,S,Cult);P.P[0]=default;m-=CCult;f.Crop='B';f.Phase=1;if(info!=null)info[15]++;continue;}
        if(c=='W'){
          if(!f.ha&&doy>=310&&doy<350&&dry){f.ha=true;if(p.aHerb?grass>p.SprayAt*1.5f:p.HerbA)Spray(f);}
          if(!f.f1&&doy>=75&&doy<200&&(G(1.02f)||doy>95)){f.f1=true;float n=p.NW*.35f;if(p.aN){n=Math.Clamp(80-(P.N1+.6f*P.N2)*.8f,15,80);m-=CTest;}Put(f,n);}
          if(!f.hs&&doy>=(p.aHerb?92:108)&&doy<140&&dry){ if(!p.aHerb){f.hs=true;if(p.HerbS)Spray(f);} else if(grass>p.SprayAt||broad>p.BroadAt){f.hs=true;Spray(f);} else if(doy>135)f.hs=true; }
          if(!f.f2&&doy>=115&&doy<200){f.f2=true;float n=(f.Last=='S'?p.NAfterBeet:p.NW)*.65f;if(p.aN){float goal=p.GoalN*Math.Clamp(.62f+P.P[0].Leaf/8,.6f,1.05f);n=Math.Clamp(goal-P.P[0].N-P.N1-.5f*P.N2-P.Hum*55,0,170);}Put(f,n);}
          if(p.aFung){ if(doy>=125&&doy<178&&dry&&P.DisF<=0&&P.Dis>p.Spots*(doy>160?2:1)&&D[day+1].Rain+D[day+2].Rain+D[day+3].Rain>1){Fungi(f);} }
          else { if(!f.fu&&p.FungDay>0&&doy>=p.FungDay&&doy<200&&dry){f.fu=true;Fungi(f);} if(p.FungDay>0&&p.Fung2>0&&!f.fu2&&doy>=p.FungDay+25&&doy<205&&dry){f.fu2=true;Fungi(f);} } }
        else if(c=='P'){ if(p.aHerb?f.Sp<3&&doy>=128&&doy<172&&day>=f.Next&&dry&&broad>p.RowAt:f.Sp<2&&doy>=(f.Sp==0?131:148)&&dry){f.Sp++;f.Next=day+9;Spray(f);}
          if(doy>=165&&doy<254&&P.P[0].Leaf>.3f){ if(p.aFung?P.DisF<=0&&P.Dis<.5f&&(D[day+1].Rain>1.5f||D[day+2].Rain>1.5f)&&D[day+1].T>8:(doy-165)%7==0){P.DisF=8;m-=CBlight;if(info!=null)info[22]++;} } }
        else if(c=='M'){ if(p.aHerb?f.Sp<3&&doy>=128&&doy<172&&day>=f.Next&&dry&&broad>p.RowAt:f.Sp<2&&doy>=(f.Sp==0?137:152)&&dry){f.Sp++;f.Next=day+9;Spray(f);} }
        else { int d0=c=='B'?134:118; if(!f.hs&&doy>=d0&&doy<200&&dry){ if(c=='B'){f.hs=true;if(p.aHerb?broad>p.BroadAt||grass>p.SprayAt:p.HerbB)Spray(f);} else {Spray(f);f.Phase++;f.hs=f.Phase>=5;} } }
        if(c=='P'){ if(doy>=250&&(dry&&G(.98f)&&(doy>=258||P.P[0].Leaf<.4f)||doy>300)){ double y=f.X.LiftNow(); if(info!=null){info[16]+=y;info[17]++;} m+=y*PotPrice; Next(f,c); } }
        else if(c=='M'){ float st=Stage(P.P[0],D,day); bool dead=P.P[0].Leaf<.4f;
          if(p.aUse&&!f.Dec&&(doy>=244&&(st>1000||dead)||doy>=278)){ f.Dec=true; double dm=P.P[0].Mass+P.P[0].Res+P.P[0].Part, gr=(P.P[0].Part+(dead?0:Math.Max(0,P.P[0].Sink-P.P[0].Part)*.8))/.86; f.Grain=gr*.96*(MaizePrice-DryPoint*(st>1080?20:27))-.3-(p.Rot[(f.Yr+1)%p.Rot.Length]=='W'?.8:0)>(dm-.8)*.95*WholePrice-CChop; }
          bool grain=p.aUse?f.Grain:!p.Whole; if(p.aUse&&!f.Dec)continue;
          if(!grain){ if((st>1010||dead||doy>288)&&doy>240&&(dry&&G(1.0f)||doy>298)){ double y=f.X.ChopNow(); if(info!=null){info[20]+=y;info[21]++;} m+=y*WholePrice-CChop; Next(f,c); } }
          else if(doy>255&&(f.X.Moisture()<.33f&&dry&&G(1.05f)||doy>318)){ double mo=f.X.Moisture(),y=f.X.HarvestNow(); if(info!=null){info[18]+=y;info[19]++;info[23]+=mo;} m+=y*(MaizePrice-DryPoint*(mo*100-14)); Next(f,c); } }
        else if(c!='S'&&doy>=200&&doy<270&&D[day].Rain<1&&(G(1.02f)||doy>245)&&Stage(P.P[0],D,day)>=M.D[(int)P.P[0].S].Ripe){ double y=f.X.HarvestNow(); if(info!=null){info[c=='W'?0:1]+=y;info[c=='W'?2:3]++;} m+=y*(c=='W'?1:BarleyPrice); Next(f,c); }
        else if(c=='S'&&(doy>=285&&G(.98f)&&dry||doy>=318)){ double y=f.X.LiftNow(); if(info!=null){info[4]+=y;info[5]++;} m+=y*BeetPrice; Next(f,c); }
      }
      if(byYear!=null)byYear[Math.Min(years-1,(day-212)/365)]+=(m-m0)/nf;
      static float th0(F f)=>f.X.Th;
      void Next(F f,char c){ var p=yearPlan!=null?yearPlan(Math.Min(years-1,(day-212)/365+(D[day].Doy>=213?0:1))):ps[f.K]; f.Last=c;f.Yr++;f.Phase=0;f.Next=0;f.f1=f.f2=f.ha=f.hs=f.fu=f.fu2=f.sub=f.lime=f.Dec=f.Grain=false;f.Sp=0; char n=p.Rot[f.Yr%p.Rot.Length]; if(p.aCrop){ char Alt(params char[] a){foreach(var z in a)if(z!=n&&p.Rot.Contains(z)&&(z!='P'||f.X.P.SickP<p.SickAt)&&(z!='S'||f.X.P.SickS<p.SickAt))return z;return 'B';}
        char o=n; if(n=='W'&&(f.Grass>p.SwapWeeds||f.Sick>p.SwapSick))n=Alt('S','P','M','B'); else if(n=='P'&&f.X.P.SickP>p.SickAt)n=Alt('S','M','W','B'); else if(n=='S'&&f.X.P.SickS>p.SickAt)n=Alt('P','M','W','B'); if((n=='S'||n=='B')&&f.X.P.Ph<p.AcidAt)n=f.X.P.SickP<p.SickAt&&p.Rot.Contains('P')?'P':'W'; if(o!=n&&info!=null)info[9]++; } f.Crop=n; }
      char Spring(F f,Plan p){foreach(var z in "SPMB")if(p.Rot.Contains(z)&&(z!='P'||f.X.P.SickP<p.SickAt)&&(z!='S'||f.X.P.SickS<p.SickAt)&&(z=='B'||fs.Count(o=>o.Crop==z)<2))return z;return 'B';}
      void Prim(F f,bool pl){Till(ref f.X.P,f.X.S,pl?Plough:Cult);Wheel(ref f.X.P,f.X.S,3.2f,.7f,.3f);f.Phase=1;f.Prim=day;f.Pl=pl;m-=pl?CPlough:CCult;if(info!=null&&pl)info[8]++;}
      void Drill(F f,Sp s,float rate,float e){Till(ref f.X.P,f.X.S,Harrow);m-=CDrill;if(f.X.P.Tilth<.40f){Till(ref f.X.P,f.X.S,Harrow);m-=.1;}Wheel(ref f.X.P,f.X.S,3.2f,.6f,.25f);Sow(ref f.X.P,0,s,rate,day,f.X.S,e);f.Phase=2;f.f1=f.f2=f.ha=f.hs=f.fu=f.fu2=false;}
      void Put(F f,float n){if(n<8)return;f.X.Fert(n);f.X.P.Ph-=n*.0004f;m-=n*CN+CPass;if(info!=null)info[6]+=n;}
      void Spray(F f){SprayWeeds(ref f.X.P);m-=CHerb;if(info!=null)info[7]++;}
      void Fungi(F f){f.X.P.DisF=25;f.X.P.Dis*=.6f;m-=CFung;if(info!=null)info[10]++;}
    }
    if(info!=null){info[0]/=Math.Max(1,info[2]);info[1]/=Math.Max(1,info[3]);info[4]/=Math.Max(1,info[5]);info[16]/=Math.Max(1,info[17]);info[23]/=Math.Max(1,info[19]);info[18]/=Math.Max(1,info[19]);info[20]/=Math.Max(1,info[21]);double q=nf*years;foreach(int k in new[]{2,3,5,6,7,8,9,10,14,15,17,19,21,22})info[k]/=q; foreach(var f in fs){info[11]+=f.X.P.RSeed/nf;info[12]+=f.X.P.C2/nf;info[13]+=f.X.P.Take/nf;}}
    return m/(nf*(double)years); }
  static T Pick<T>(Random r,params T[] a)=>a[r.Next(a.Length)];
  static Plan Change(Random r,Plan q,double share,int looks){ bool G()=>r.NextDouble()<share;
    if(G())q=q with{Rot=Pick(r,"WWB","WB","WBS","WWS","WBWS","WWBS","WPWB","PWWB","WP","WMB","MWB","M","WPSB","WPBM","PWSB","WMWB")}; if(G())q=q with{Drill=Pick(r,248,255,262,269,276)}; if(G())q=q with{PloughEvery=Pick(r,0,1,1,2,3,4)}; if(G())q=q with{SubEvery=Pick(r,0,0,2,3,5)}; if(G())q=q with{FungDay=Pick(r,0,140,148,156,164)}; if(G())q=q with{Fung2=Pick(r,0,0,1)};
    if(G())q=q with{NW=Pick(r,70f,90,110,130,150,170)}; if(G())q=q with{NAfterBeet=Pick(r,70f,100,130)}; if(G())q=q with{NB=Pick(r,30f,50,75,100)}; if(G())q=q with{HerbA=r.Next(2)==0}; if(G())q=q with{HerbS=r.Next(3)>0}; if(G())q=q with{HerbB=r.Next(2)==0};
    if(G())q=q with{LimeEvery=Pick(r,0,3,5,8,12)};
    if(looks!=0){ if(G())q=q with{Whole=r.Next(3)>0}; for(int k=0;k<NL;k++)if((looks>>k&1)==1&&G())q=Set(q,k,r.Next(3)>0);
      if(G())q=q with{PloughAt=Pick(r,1f,3,10,25,60)}; if(G())q=q with{SprayAt=Pick(r,1f,3,8,20)}; if(G())q=q with{Spots=Pick(r,.03f,.06f,.12f,.2f)}; if(G())q=q with{GoalN=Pick(r,130f,150,170,190,210,230)}; if(G())q=q with{Pan=Pick(r,.12f,.18f,.25f,.35f)}; if(G())q=q with{SwapWeeds=Pick(r,15f,40,100,1e9f)}; if(G())q=q with{SwapSick=Pick(r,.35f,.55f,.75f,2f)}; if(G())q=q with{Late=Pick(r,5,10,16)}; if(G())q=q with{LimeAt=Pick(r,5.5f,5.8f,6.1f,6.4f)}; if(G())q=q with{ResowAt=Pick(r,50f,80,110,140)}; if(G())q=q with{SickAt=Pick(r,.1f,.2f,.35f,2f)}; if(G())q=q with{LastW=Pick(r,285,296,310,330)}; if(G())q=q with{RowAt=Pick(r,.2f,.6f,1.5f)}; if(G())q=q with{BroadAt=Pick(r,4f,8f,16f)}; if(G())q=q with{Trash=Pick(r,3f,5f,8f,1e9f)}; }
    return q; }
  // Plans are improved step by step from the best found so far. perSoil: each soil may get habits of its own. looks: bit per detail that may be used.
  public static Plan[] Search(Plan[]? from,bool perSoil,int looks,int years,int games,int seedFrom,int tries,int rs){ var r=new Random(rs); var list=new List<(double v,Plan[] p)>();
    double Val(Plan[] q,int a,int n){double t=0;for(int g=0;g<n;g++)t+=Run(q,years,seedFrom+a+g);return t/n;}
    Plan[] New(Plan[]? near,double share){ var b=near??new[]{new Plan(),new Plan(),new Plan()}; if(!perSoil){var one=Change(r,b[0],share,looks);return new[]{one,one,one};} var q=(Plan[])b.Clone(); int only=near!=null&&r.Next(2)==0?r.Next(3):-1; for(int k=0;k<3;k++)if(only<0||only==k)q[k]=Change(r,b[k],share*(only<0?1:1.6),looks); return q; }
    const int R=6; var batch=new List<Plan[]>(); if(from!=null)batch.Add(from); for(int i=0;i<tries/R;i++)batch.Add(from==null?New(null,1):New(from,i%2==0?.12:.3));
    for(int round=0;round<R;round++){ var vals=new double[batch.Count]; Parallel.For(0,batch.Count,i=>vals[i]=Val(batch[i],0,games)); for(int i=0;i<batch.Count;i++)list.Add((vals[i],batch[i])); list=list.OrderByDescending(q=>q.v).Take(10).ToList(); if(round<R-1)batch=Enumerable.Range(0,tries/R).Select(i=>New(list[i%6].p,.12)).ToList(); }
    var top=list.Take(8).Select(q=>q.p).ToList(); if(from!=null)top.Add(from); var v2=new double[top.Count]; Parallel.For(0,top.Count,i=>v2[i]=Val(top[i],100,games*3)); return top[Array.IndexOf(v2,v2.Max())]; }
}
