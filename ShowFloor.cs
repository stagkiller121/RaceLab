using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22, the car show (user: "When the player is shopping for a car, have them in a car show setting and each time they toggle to another car, the current
 // preview car they are looking at drives out of the car shop and then the new car spawns in"): its rules as plain numbers, without a call to Unity
 // (VerifyV22Show.cs). DealerShow.cs draws it, DealerDesk.cs is the screen round it.
 public enum ShowDo {None,Coming,Stands,Starting,Going}
 // Which car stands on the turntable, which drive in and out. Lengths in metres, X along the way through the hall (0: the table): a car comes in at
 // negative X and leaves at positive X. Its place in the hall is X*Way, its heading Way*90 degrees while it drives and Turn while it stands.
 public sealed class ShowFloor {
  public const float Hall=11f,Dark=2.5f,Brake=9f,Pull=8f,Fast=17f,Wait=.2f,Fire=.5f,Follow=.25f,TurnMax=3.5f,TurnPull=15.7f,Idle=.21f;
  public sealed class Car {public int Key=-1,Way=1;public float Len=4.5f,X,V,Roll,T;public ShowDo Do;public bool Seen{get{return Do!=ShowDo.None&&X+Len*.5f>-(Hall+1f)&&X-Len*.5f<Hall+1f;}}}
  public readonly Car[] Cars={new Car(),new Car(),new Car()};
  public int Want=-1;public float WantLen=4.5f,Turn=(float)(Math.PI/2),Spin,Slow=1f;public int Dir=1;float wantFor,rest;Car last;bool away; // last: the newest car in the hall; away: it drives out and nobody follows; Slow: how fast the table turns by itself
  public int Alive{get{int n=0;for(int i=0;i<Cars.Length;i++)if(Cars[i].Do!=ShowDo.None)n++;return n;}}
  public Car Newest{get{return last;}}
  public bool Settled{get{return last!=null&&last.Do==ShowDo.Stands&&last.Key==Want&&!away;}}
  public bool Leaving{get{return away;}}public bool Empty{get{return away&&Alive==0;}}
  public void Clear(){foreach(Car c in Cars){c.Do=ShowDo.None;c.Key=-1;}last=null;Want=-1;Dir=1;Turn=(float)(Math.PI/2);Spin=rest=0f;away=false;}
  public void Choose(int key,float len){away=false;if(key==Want)return;Want=key;WantLen=len;wantFor=0f;}
  // Without driving: it simply stands there.
  public void Put(int key,float len){Clear();Want=key;WantLen=len;last=Cars[0];last.Key=key;last.Len=len;last.X=last.V=last.Roll=0f;last.Do=ShowDo.Stands;}
  // By hand: the car on the table turns with it.
  public void Turned(float by){if(by!=0f&&Math.Abs(by)<4f&&last!=null&&last.Do==ShowDo.Stands){Turn=Wrap(Turn+by);rest=0f;}}
  // The car on the table drives out into the street, and no other comes.
  public void Away(){if(away||last==null)return;away=true;wantFor=Wait;}
  static float Start(float len){return -(Hall+Dark+len*.5f);}
  Car Room(){foreach(Car c in Cars)if(c.Do==ShowDo.None)return c;return null;}
  void Send(Car c){last=c;c.Key=Want;c.Len=WantLen;c.Way=Dir;c.X=Start(WantLen);c.V=0f;c.Roll=0f;c.T=0f;c.Do=ShowDo.Coming;}
  public static float Wrap(float a){if(!(Math.Abs(a)<1e4f))return 0f;while(a>Math.PI)a-=(float)(2*Math.PI);while(a<-Math.PI)a+=(float)(2*Math.PI);return a;}
  float Ahead(Car c){float room=1e9f;for(int i=0;i<Cars.Length;i++){Car o=Cars[i];if(o!=c&&o.Do!=ShowDo.None&&o.X>c.X)room=Math.Min(room,o.X-o.Len*.5f-c.X-c.Len*.5f);}return room;}
  float Off(){return Wrap(Dir*(float)(Math.PI/2)-Turn);}
  public void Step(float dt){if(!(dt>0f))return;if(dt>.05f)dt=.05f;wantFor+=dt;if(Want<0)return;
   if(last==null||last.Do==ShowDo.None&&!away){if(away)return;if(last==null){Dir=1;Turn=(float)(Math.PI/2);}Send(Room());}
   bool other=away||last.Key!=Want||last.Do==ShowDo.Going;float k=other&&!away&&last.Do!=ShowDo.Stands?1.6f:1f,ds=dt*k;
   if(other){
    if(last.Do==ShowDo.Stands){if(wantFor>=Wait){last.Do=ShowDo.Starting;last.T=0f;last.Way=Dir=Math.Sin(Turn)>=0?1:-1;}}
    else if(last.Do==ShowDo.Coming){if(!last.Seen){if(away)last.Do=ShowDo.None;else{float x=Start(WantLen);last.Key=Want;last.Len=WantLen;last.X=x;}}else if(away||Room()!=null){last.Do=ShowDo.Going;last.T=0f;}}
    else if(last.Do==ShowDo.Going&&!away&&last.T>=Follow&&last.X-last.Len*.5f>-(Hall+Dark)+2f){Car r=Room();if(r!=null)Send(r);}
   }else if(last.Do==ShowDo.Starting){last.Do=ShowDo.Stands;rest=0f;}
   for(int i=0;i<Cars.Length;i++){Car c=Cars[i];if(c.Do==ShowDo.None)continue;c.T+=ds;
    if(c.Do==ShowDo.Starting){float off=Off(),step=(float)Math.Min(TurnMax,Math.Min(Spin+TurnPull*ds,Math.Sqrt(2*TurnPull*Math.Abs(off))));Spin=step;if(Math.Abs(off)<=step*ds+.003f){Turn=Dir*(float)(Math.PI/2);Spin=0f;if(c.T>=Fire){c.Do=ShowDo.Going;c.T=0f;c.V=0f;}}else Turn=Wrap(Turn+Math.Sign(off)*step*ds);}
    else if(c.Do==ShowDo.Going){float room=Ahead(c);c.V=Math.Min(Fast,c.V+Pull*ds);if(room<4f)c.V=Math.Min(c.V,Math.Max(0f,room-1f)/.3f);c.X+=c.V*ds;c.Roll+=c.V*ds;if(c.X-c.Len*.5f>Hall+Dark)c.Do=ShowDo.None;}
    else if(c.Do==ShowDo.Coming){float room=Ahead(c),slow=Math.Max(0f,Math.Min(1f,(room-1.5f)/3f));
     /* (the square root of the way left falls evenly: it stands at exactly 0, whatever the frame rate) */
     float r=-c.X,q=(float)Math.Sqrt(Math.Max(0f,r))-(float)Math.Sqrt(Brake*.5)*ds*slow,n=q<=.02f?0f:q*q;c.V=(r-n)/ds;c.Roll+=r-n;c.X=-n;if(n==0f){c.X=0f;c.V=0f;c.Do=ShowDo.Stands;c.T=0f;rest=0f;Turn=Dir*(float)(Math.PI/2);Spin=0f;}}
    else if(c.Do==ShowDo.Stands){rest+=dt;Spin=Idle*Slow*Math.Max(0f,Math.Min(1f,(rest-.8f)/1.5f));Turn=Wrap(Turn+Spin*dt);}
   }}
 }

 // Where the show's camera stands. Metres and radians; the car's middle on the floor is 0,0,0, the camera looks along +Z at yaw 0.
 public sealed class ShowCam {
  public const float Fov=38f,Rest=.12f,Low=.03f,High=.6f;static readonly float K=(float)Math.Tan(Fov*.5*Math.PI/180);
  static readonly float[] Shots={0f,.12f,1f, -.34f,.05f,.86f, .3f,.24f,1.08f, .12f,.04f,.8f}; // yaw, tilt, times the distance
  public float Yaw,Tilt=Rest,Zoom=1f,Hand,Dist=12f,Wide;float idle,shotFor;int shot;float shotYaw,shotTilt,shotNear=1f;bool any;
  public float X,Y,Z,Side; // the camera's place; Side: how far it was moved over so the car stands in the free part of the screen
  public static float Fit(float len,float wid,float high,float free,float aspect){float l=(float)Math.Sqrt(len*len+wid*wid),wide=K*aspect;return Math.Max(3.2f,Math.Max(l*.5f/(Math.Max(.15f,free)*.92f*wide),high*.5f/(.34f*K))+wid*.5f);}
  public void Touch(){idle=0f;}
  public void Reset(){Tilt=Rest;Zoom=1f;idle=shotFor=0f;shot=0;shotYaw=shotTilt=0f;shotNear=1f;Wide=0f;any=false;}
  static float To(float a,float b,float rate,float dt){return b+(a-b)*(float)Math.Exp(-rate*dt);}
  // x0, x1: the part of the screen between the panels (pixels, of w x h). moving: a car drives in or out: from further away. still: no moves of its own.
  public void Step(float dt,float len,float wid,float high,float x0,float x1,float w,float h,bool moving,bool still){if(!(w>1f)||!(h>1f)||!(dt>=0f))return;float a=w/h,free=(x1-x0)/w,mid=(x0+x1)/w-1f;idle+=dt;
   if(moving||still||idle<6f){shot=0;shotFor=0f;}else if((shotFor+=dt)>9f){shotFor=0f;shot=(shot+1)%4;}
   shotYaw=To(shotYaw,Shots[shot*3],1.4f,dt);shotTilt=To(shotTilt,Shots[shot*3+1]-Rest,1.4f,dt);shotNear=To(shotNear,Shots[shot*3+2],1.4f,dt);Wide=To(Wide,moving?1f:0f,moving?5f:2.2f,dt);
   float d=Fit(len,wid,high,free,a)*Zoom*shotNear;d+=(Math.Max(d,17f)-d)*Wide;Dist=any?To(Dist,d,4f,dt):d;any=true;
   float yaw=shotYaw*(1f-Wide),tilt=Math.Max(Low,Math.Min(High,Tilt+shotTilt));Yaw=yaw;Hand=tilt;Side=mid*K*a*Dist;double cy=Math.Cos(yaw),sy=Math.Sin(yaw),ct=Math.Cos(tilt),st=Math.Sin(tilt);
   X=(float)(-sy*ct*Dist-cy*Side);Y=(float)(high*.45f+st*Dist);Z=(float)(-cy*ct*Dist+sy*Side);if(Y<.35f)Y=.35f;}
 }

 // Small rules of the show and where the screen's parts lie.
 public static class ShowRules {
  public const float Wide=4.4f,High=4.4f,Long=16f; // bigger ones are drawn smaller, all of it
  static float C01(float v){return v>0f?v<1f?v:1f:0f;}static bool Good(float v){return v>.1f&&v<1e4f;}
  public static float Shrink(Vector3 s){if(!Good(s.x)||!Good(s.y)||!Good(s.z))return 1f;return Math.Min(1f,Math.Min(Wide/s.x,Math.Min(High/s.y,Long/s.z)));}
  // How far the nose goes down (radians): braking on the way in, up as it pulls away.
  public static float Dip(ShowDo d,float v,float t){return d==ShowDo.Coming?.022f*C01(v/6f):d==ShowDo.Going?-.018f*C01(1f-t/.8f):0f;}
  // The engine, 0 to 1.
  public static float Rev(ShowDo d,float v,float t){switch(d){case ShowDo.Starting:return .15f+.75f*(float)Math.Exp(-80.0*(t-.18)*(t-.18));case ShowDo.Going:return .25f+.6f*C01(v/17f);case ShowDo.Coming:return .15f+.45f*C01(v/17f);default:return 0f;}}
  public static bool Lights(ShowDo d){return d==ShowDo.Starting||d==ShowDo.Going||d==ShowDo.Coming;}
  // The picture's size for a screen: its longest side, by how much the effects may cost.
  public static int Quality(int level,int screen){float k=level<=0?.7f:level==1?1f:level==2?1.25f:1.5f;return Math.Max(640,Math.Min(level<=0?1280:level==1?1920:level==2?2880:3840,(int)(Math.Max(1,screen)*k)));}
  // The list on the left, the car's figures on the right, the hall seen between x0 and x1. S: pixels to one unit of the window kit. When large letters leave too little between them, the right one goes under the left.
  public static bool Places(float w,float h,float s,out Rect left,out Rect right,out float x0,out float x1){float top=74f*s,tall=Math.Max(120f*s,h-150f*s),m=18f*s,l=Math.Min(w*.44f,Math.Max(400f*s,Math.Min(620f*s,w*.30f))),r=Math.Min(w*.4f,Math.Max(330f*s,Math.Min(480f*s,w*.24f)));
   bool under=w-2f*m-l-r<w*.26f;if(!under){left=new Rect(m,top,l,tall);right=new Rect(w-m-r,top,r,tall);x0=left.xMax;x1=right.x;return false;}
   l=Math.Min(w-2f*m,Math.Max(l,r));float half=(tall-10f*s)*.5f;left=new Rect(m,top,l,half);right=new Rect(m,top+half+10f*s,l,half);x0=left.xMax;x1=Math.Max(x0+w*.15f,w-m);return true;}
 }

 // What a shop takes off for this player, asking for less, and the list of wishes.
 public static class ShowDeal {
  // Everything a shop takes off together: never so much that a car could be sold again for more than it cost (half its price comes back; REP takes up to 15% more).
  public const float Most=.35f;
  public static float Sum(float week,float regular,float haggled){float s=Pos(week)+Pos(regular)+Pos(haggled);return s<Most?s:Most;}
  static float Pos(float v){return v>0f&&v<1f?v:0f;}
  // A regular: by the cars bought at this shop.
  static readonly int[] steps={1,3,6};static readonly float[] offs={.02f,.04f,.06f};
  public static float Regular(int bought){float o=0f;for(int i=0;i<steps.Length;i++)if(bought>=steps[i])o=offs[i];return o;}
  public static int ToNext(int bought){for(int i=0;i<steps.Length;i++)if(bought<steps[i])return steps[i]-Math.Max(0,bought);return 0;}
  // Haggling: a needle runs to and fro, faster as time passes; stopped in the green it is worth 2 to 6 percent, elsewhere nothing. Once a day at each shop.
  public const float Patience=8f;
  public static float Needle(float t){if(!(t>0f))return 0f;double p=t*1.05+t*t*.05,f=p-Math.Floor(p/2)*2;return (float)(f<1?f:2-f);}
  public static void Green(uint seed,long day,out float mid,out float half){uint h=DealerBook.Mix(DealerBook.Mix(seed,77u),(uint)day);mid=.22f+.62f*((h%1000u)/999f);half=.075f+.03f*((h>>12)%100u)/99f;}
  public static int Haggled(float at,float mid,float half){float d=Math.Abs(at-mid);if(!(d<=half))return 0;return 2+(int)(4.999f*(1f-d/half));}
  // The note a shop's day leaves: "<day>:<percent>".
  public static string Note(long day,int percent){return day.ToString(System.Globalization.CultureInfo.InvariantCulture)+":"+percent.ToString(System.Globalization.CultureInfo.InvariantCulture);}
  public static int Today(string note,long day){if(string.IsNullOrEmpty(note))return -1;int c=note.IndexOf(':');long d;int p;if(c<1||!long.TryParse(note.Substring(0,c),out d)||d!=day||!int.TryParse(note.Substring(c+1),out p))return -1;return p<0?0:p>6?6:p;}
  public static string Shop(uint seed){return seed.ToString("x8");}
  // What has been told this week: "<week>|<shop and car>|..." True: this hasn't been.
  public static bool Tell(ref string note,long week,uint seed,string model,bool special){uint h=2166136261u;foreach(char c in model??"")h=(h^c)*16777619u;string key=DealerBook.Mix(DealerBook.Mix(seed,h),special?9u:4u).ToString("x8"),head=week.ToString(System.Globalization.CultureInfo.InvariantCulture);if(string.IsNullOrEmpty(note)||!(note==head||note.StartsWith(head+"|",StringComparison.Ordinal)))note=head;if((note+"|").IndexOf("|"+key+"|",StringComparison.Ordinal)>=0)return false;if(note.Length>4000)return false;note+="|"+key;return true;}
  // The wish list, one line of text.
  public const int Wishes=12;
  static string Clean(string model){return (model??"").Replace('|','/').Replace('\n',' ').Replace('\r',' ');}
  public static bool Wished(string note,string model){if(string.IsNullOrEmpty(note)||string.IsNullOrEmpty(model))return false;return ("|"+note+"|").IndexOf("|"+Clean(model)+"|",StringComparison.Ordinal)>=0;}
  public static string Wish(string note,string model,bool on){string c=Clean(model);if(c.Length==0)return note??"";List<string> l=new List<string>((note??"").Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries));l.RemoveAll(x=>x==c);if(on){l.Add(c);while(l.Count>Wishes)l.RemoveAt(0);}return string.Join("|",l.ToArray());}
 }

 // The hall and its pictures as numbers. (Offline they can be painted without the game: that is how the hall was looked at first.)
 public sealed class ShowShape {
  public readonly List<Vector3> V=new List<Vector3>();public readonly List<Vector2> U=new List<Vector2>();public readonly List<Color> C=new List<Color>();public readonly List<int> T=new List<int>();
  public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector2 ua,Vector2 ub,Vector2 uc,Vector2 ud,Color ca,Color cb,Color cc,Color cd){int n=V.Count;V.Add(a);V.Add(b);V.Add(c);V.Add(d);U.Add(ua);U.Add(ub);U.Add(uc);U.Add(ud);C.Add(ca);C.Add(cb);C.Add(cc);C.Add(cd);T.Add(n);T.Add(n+1);T.Add(n+2);T.Add(n);T.Add(n+2);T.Add(n+3);}
  public void Plain(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color near,Color far){Vector2 u=new Vector2(.5f,.5f);Quad(a,b,c,d,u,u,u,u,near,near,far,far);}
 }
 public static class ShowArt {
  public const float X=11f,Back=9f,Front=-30f,Tall=6.5f,DoorZ=2.7f,DoorY=4.6f,Out=16f,Table=3.4f;public static readonly Color Teal=new Color(.16f,.9f,.74f,1f);
  static Color G(float v){return new Color(v,v,v,1f);}static Vector3 P(float x,float y,float z){return new Vector3(x,y,z);}
  // The way out behind each door: a dark passage with a light along its ceiling.
  public static ShowShape Ways(){ShowShape s=new ShowShape();Color near=new Color(.2f,.215f,.24f),far=new Color(.045f,.05f,.06f),road=new Color(.17f,.18f,.2f),dark=new Color(.03f,.034f,.04f);for(int k=-1;k<=1;k+=2){float a=X*k,b=(X+Out)*k,z=DoorZ,y=DoorY;
    s.Plain(P(a,0f,-z),P(a,0f,z),P(b,0f,z),P(b,0f,-z),road,far);s.Plain(P(a,y,-z),P(a,y,z),P(b,y,z),P(b,y,-z),near,far);s.Plain(P(a,0f,z),P(a,y,z),P(b,y,z),P(b,0f,z),near,far);s.Plain(P(a,0f,-z),P(a,y,-z),P(b,y,-z),P(b,0f,-z),near,far);s.Plain(P(b,0f,-z),P(b,0f,z),P(b,y,z),P(b,y,-z),dark,dark);
    for(int q=-1;q<=1;q+=2){float z0=(z-.55f)*q,z1=(z-.3f)*q;s.Plain(P(a,y-.03f,z0),P(a,y-.03f,z1),P(b,y-.03f,z1),P(b,y-.03f,z0),new Color(.9f,.95f,1f),new Color(.3f,.34f,.4f));}}return s;}
  // The walls and the ceiling: u in 22 m along the wall, v its height. Darker towards the corners and the front.
  public static ShowShape Walls(){ShowShape s=new ShowShape();float[] x={-X,-7.5f,7.5f,X},sh={.72f,1f,1f,.72f};for(int i=0;i<3;i++)Wall(s,P(x[i],0f,Back),P(x[i+1],0f,Back),0f,Tall,(x[i]+X)/22f,(x[i+1]+X)/22f,sh[i],sh[i+1]);
   for(int k=-1;k<=1;k+=2){Side(s,k,Back,DoorZ,0f,Tall,.72f,1f);Side(s,k,DoorZ,-DoorZ,DoorY,Tall,1f,1f);Side(s,k,-DoorZ,-14f,0f,Tall,1f,.86f);Side(s,k,-14f,Front,0f,Tall,.86f,.6f);}
   Vector2 u=new Vector2(.0625f,.985f);Color a=G(.92f),b=G(.7f);s.Quad(P(-X,Tall,Back),P(X,Tall,Back),P(X,Tall,Front),P(-X,Tall,Front),u,u,u,u,b,b,a,a);return s;}
  static void Side(ShowShape s,int k,float z0,float z1,float y0,float y1,float a,float b){Wall(s,P(X*k,0f,z0),P(X*k,0f,z1),y0,y1,(Back-z0)/22f,(Back-z1)/22f,a,b);}
  static void Wall(ShowShape s,Vector3 a,Vector3 b,float y0,float y1,float u0,float u1,float ca,float cb){Vector3 up=Vector3.up;s.Quad(a+up*y0,b+up*y0,b+up*y1,a+up*y1,new Vector2(u0,y0/Tall),new Vector2(u1,y0/Tall),new Vector2(u1,y1/Tall),new Vector2(u0,y1/Tall),G(ca),G(cb),G(cb),G(ca));}
  // What shines: lamps under the ceiling, the frames of the doors.
  public static ShowShape Lamps(){ShowShape s=new ShowShape();Color w=new Color(.97f,.985f,1f);foreach(float z in new[]{6.2f,2.2f,-2.4f,-8f,-15f})s.Plain(P(-7.5f,Tall-.05f,z),P(7.5f,Tall-.05f,z),P(7.5f,Tall-.05f,z-.45f),P(-7.5f,Tall-.05f,z-.45f),w,w);
   const float t=.09f;for(int k=-1;k<=1;k+=2){float x=(X-.03f)*k,z=DoorZ,y=DoorY;s.Plain(P(x,0f,z),P(x,0f,z+t),P(x,y+t,z+t),P(x,y+t,z),Teal,Teal);s.Plain(P(x,0f,-z),P(x,0f,-z-t),P(x,y+t,-z-t),P(x,y+t,-z),Teal,Teal);s.Plain(P(x,y,-z),P(x,y+t,-z),P(x,y+t,z),P(x,y,z),Teal,Teal);}return s;}
  public static ShowShape Floor(){ShowShape s=new ShowShape();s.Quad(P(-X,0f,Front),P(-X,0f,Back),P(X,0f,Back),P(X,0f,Front),new Vector2(0f,0f),new Vector2(0f,1f),new Vector2(1f,1f),new Vector2(1f,0f),Color.white,Color.white,Color.white,Color.white);return s;}
  // One square of 2 x 2: lying on the floor, or standing (it faces whoever looks along +Z).
  public static ShowShape Square(bool lies){ShowShape s=new ShowShape();Color w=Color.white;if(lies)s.Quad(P(-1f,0f,-1f),P(-1f,0f,1f),P(1f,0f,1f),P(1f,0f,-1f),new Vector2(0f,0f),new Vector2(0f,1f),new Vector2(1f,1f),new Vector2(1f,0f),w,w,w,w);else s.Quad(P(-1f,-1f,0f),P(-1f,1f,0f),P(1f,1f,0f),P(1f,-1f,0f),new Vector2(0f,0f),new Vector2(0f,1f),new Vector2(1f,1f),new Vector2(1f,0f),w,w,w,w);return s;}
  // The cloth of light over a car just bought: half a metre wider than nothing, 1 x 1 x 1, rounded, clear at its hem.
  public static ShowShape Cloth(){ShowShape s=new ShowShape();const int n=28;Vector2 u=new Vector2(.5f,.5f);Color hem=new Color(.55f,1f,.92f,.35f),top=new Color(.95f,1f,1f,.95f);Vector3 mid=P(0f,1.03f,0f);
   for(int i=0;i<n;i++){Vector3 a=Round(i,n),b=Round(i+1,n),up=Vector3.up*.86f;s.Quad(a,b,b*.97f+up,a*.97f+up,u,u,u,u,hem,hem,top,top);s.Quad(a*.97f+up,b*.97f+up,b*.7f+Vector3.up,a*.7f+Vector3.up,u,u,u,u,top,top,top,top);s.Quad(a*.7f+Vector3.up,b*.7f+Vector3.up,mid,mid,u,u,u,u,top,top,top,top);}return s;}
  static Vector3 Round(int i,int n){double a=2*Math.PI*i/n,c=Math.Cos(a),d=Math.Sin(a),k=Math.Pow(c*c*c*c+d*d*d*d,-.25);return P((float)(c*k*.5),0f,(float)(d*k*.5));}

  static byte B(float v){return (byte)(v<=0f?0f:v>=1f?255f:v*255f+.5f);}
  public static Color32[] WallsPicture(int w,int h){Color32[] px=new Color32[w*h];float[] pool=new float[w];for(int x=0;x<w;x++){float u=(x+.5f)/w*8f,d=(u-(float)Math.Floor(u)-.5f)*2.6f;pool[x]=.17f*(float)Math.Exp(-d*d);}
   for(int y=0;y<h;y++){float v=(y+.5f)/h,k=1f-v;bool skirt=v<.03f,band=v>.6f&&v<.63f,edge=v>.585f&&v<.645f;for(int x=0;x<w;x++){Color32 c;if(skirt)c=new Color32(51,54,59,255);else if(band)c=new Color32(41,230,189,255);else{float l=pool[x]*k*(edge?.4f:1f)+(edge?-.03f:0f);if(x%(w/8)==0)l-=.035f;c=new Color32(B(.59f+(.46f-.59f)*v+l),B(.62f+(.49f-.62f)*v+l+(edge?.03f:0f)),B(.66f+(.53f-.66f)*v+l+(edge?.02f:0f)),255);}px[y*w+x]=c;}}return px;}
  // Light round the table, tiles of two metres. clear: how much shines through it from below (the car upside down).
  public static Color32[] FloorPicture(int n,float solid){Color32[] px=new Color32[n*n];byte a=B(solid);float dz=(Back-Front)/n,dx=2f*X/n;float[] ex=new float[n],ez=new float[n];bool[] lx=new bool[n],lz=new bool[n];for(int i=0;i<n;i++){float x=-X+(i+.5f)*dx,z=Front+(i+.5f)*dz;ex[i]=(float)Math.Exp(-x*x/60f);ez[i]=(float)Math.Exp(-z*z/60f);lx[i]=Math.Abs(x/2f-(float)Math.Round(x/2f))*2f<dx*.6f;lz[i]=Math.Abs(z/2f-(float)Math.Round(z/2f))*2f<dz*.6f;}
   for(int y=0;y<n;y++)for(int x=0;x<n;x++){float l=.26f*ex[x]*ez[y]-(lx[x]||lz[y]?.045f:0f);px[y*n+x]=new Color32(B(.47f+l),B(.49f+l),B(.52f+l),a);}return px;}
  // The table: a rim of light and marks inside it, so that its turning shows.
  public static Color32[] TablePicture(int n,float solid){Color32[] px=new Color32[n*n];float soft=2f/n;for(int y=0;y<n;y++)for(int x=0;x<n;x++){float dx=(x+.5f)/n*2f-1f,dy=(y+.5f)/n*2f-1f,r=(float)Math.Sqrt(dx*dx+dy*dy);if(r>1f+soft){px[y*n+x]=new Color32(160,165,170,0);continue;}float a=Math.Max(0f,Math.Min(1f,(1f-r)/soft*.7f+.5f));Color32 c;
     if(r>.93f&&r<.98f)c=new Color32(41,230,189,255);else{float l=0f;if(r>.86f&&r<.915f){double q=Math.Atan2(dy,dx)*24/(2*Math.PI);if(Math.Abs(q-Math.Round(q))<.07)l=-.22f;}else if(r>=.98f||r>=.915f&&r<=.93f)l=-.2f;else if(Math.Abs(r-.45f)<.004f)l=-.07f;c=new Color32(B(.72f+l-.06f*r),B(.74f+l-.06f*r),B(.77f+l-.06f*r),B(solid));}
     c.a=(byte)(c.a*a);px[y*n+x]=c;}return px;}
  public static Color32[] SoftPicture(int n){Color32[] px=new Color32[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float dx=(x+.5f)/n*2f-1f,dy=(y+.5f)/n*2f-1f,a=Math.Max(0f,Math.Min(1f,1f-(float)Math.Sqrt(dx*dx+dy*dy)));px[y*n+x]=new Color32(255,255,255,(byte)(255f*a*a*(3f-2f*a)));}return px;}
 }
}
