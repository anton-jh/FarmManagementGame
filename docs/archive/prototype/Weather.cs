public struct Day { public float T, Tmin, Rain, Rs, Et; public int Doy, Year; public float DD0, DD5, DD8; } // DD = running sums since the start
public sealed class Weather {
  // Lund 1991-2020, SMHI
  static readonly double[] Tm={0.9,1.0,3.2,7.8,12.4,15.8,18.3,17.9,14.0,9.3,5.2,2.3};
  static readonly double[] Rm={54.5,42.7,39.7,33.9,43.1,62.9,62.3,79.3,60.5,68.1,61.3,67.8};
  static readonly double[] Wd={10.8,9.3,8.7,6.4,8.0,9.2,8.8,10.5,9.3,11.0,11.4,13.0};
  static readonly double[] Rs={50.4,104.8,258.1,433.8,590.8,610.2,597.6,486.7,313.2,162.7,60.5,33.5};
  static readonly int[] Md={31,28,31,30,31,30,31,31,30,31,30,31};
  public readonly Day[] D; public readonly double[,] MonthRain, MonthT; public static bool Flat=false;
  public static int MonthOf(int doy,out double frac){int m=0,d=doy-1;while(d>=Md[m]){d-=Md[m];m++;}frac=(d+0.5)/Md[m];return m;}
  static double Interp(double[] a,int m,double f){ int o=f<0.5?(m+11)%12:(m+1)%12; double w=Math.Abs(f-0.5); return a[m]*(1-w)+a[o]*w; }
  static double SatFrac(double T){ double es=0.6108*Math.Exp(17.27*T/(T+237.3)); double s=4098*es/((T+237.3)*(T+237.3)); return s/(s+0.066); }
  public Weather(int years,int seed){
    var r=new Random(seed); D=new Day[years*365]; MonthRain=new double[years,12]; MonthT=new double[years,12];
    double an=0, wetF=1, toff=0; int left=0; bool wet=false; double dd0=0,dd5=0,dd8=0;
    for(int i=0;i<D.Length;i++){
      int doy=i%365+1; int m=MonthOf(doy,out var f); bool winter=m<=1||m>=10;
      if(left--<=0){ left=20+r.Next(31); double z=N(r); wetF=Math.Clamp(1+0.40*z,0.25,1.9); double c=N(r);
        toff = winter ? 1.1*z+1.3*c : -0.75*z+0.8*c; }
      double p=Math.Min(0.92,Wd[m]/Md[m]*wetF*0.98), rho=0.30; wet=r.NextDouble()<(wet?p+rho*(1-p):p*(1-rho));
      double rain=0; if(wet){ double mean=Rm[m]*0.97/Wd[m]-1; double e=-Math.Log(1-r.NextDouble()); rain=1+mean*(0.80*e+0.10*e*e)*Math.Pow(wetF,0.25); }
      an=0.75*an+0.66*(winter?2.9:2.3)*N(r)*0.98;
      double T=Interp(Tm,m,f)+an+toff+(winter?0.4*(wet?1:-0.55):-0.5*(wet?1:-0.45));
      double pw=Wd[m]/Md[m]; double cl=wet?0.66:(1-0.66*pw)/(1-pw); double rs=Interp(Rs,m,f)/Md[m]*Math.Min(1.45,cl*(0.8+0.4*r.NextDouble()));
      double et=0.65*SatFrac(T)*rs/2.45; if(et<0.05)et=0.05;
      dd0+=Math.Max(0,T); dd5+=Math.Max(0,T-5); dd8+=Math.Max(0,T-8);
      D[i]=new Day{T=(float)T,Tmin=(float)(T-(wet?2.2:5.2)),Rain=(float)rain,Rs=(float)rs,Et=(float)et,Doy=doy,Year=i/365,DD0=(float)dd0,DD5=(float)dd5,DD8=(float)dd8};
      MonthRain[i/365,m]+=rain; MonthT[i/365,m]+=T/Md[m];
    } }
  static double N(Random r){ return Math.Sqrt(-2*Math.Log(1-r.NextDouble()))*Math.Cos(2*Math.PI*r.NextDouble()); }
}
