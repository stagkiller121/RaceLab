using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: the garage's new lines - wrap, body parts, saved looks and set-ups, tyres, the rest of the set-up, moving lights, headlights,
 // horn - on the workbench of GarageBench.cs. Plain data and maths like it: what needs the game is asked through the delegates below.
 public sealed partial class GarageBench {
  public bool NoSkin,NoKit; // NoSkin: nothing can be drawn on this model; NoKit: a motorcycle, it wears no body parts
  public Func<RmSpec> Fresh;public Action<string> Say,Copy_;public Func<string> Paste_,LimitLine;public Action<int> Honk;public Action Stored;public Func<int> Shows;public Action<int> Show; // the car's own numbers, made anew; words for the player; the clipboard; tonight's limit; a horn tried; the saved lists have changed; who has things drawn on their cars
  public int Slot=1,Goal=1;public string Answer="",KeepName=""; // the colour being mixed on the wrap page; what it is to be set up for, and what came of it
  public static readonly string[] Slots={"Car","First","Second","Third"},Horns={"Standard","Deep","Two tones","Lorry","Old squeeze","Fanfare","Chirp","Alarm"};
  void More(){Tabs[0]=Before(Before(Before(Tabs[0],"Tyre smoke",GlowMore()),"Nitro colour",SmokeMore()),"All of it",Lamps());Tabs[1]=Before(Tabs[1],"Take every part off",TyreRows());Tabs[2]=Before(Tabs[2],"Set-up back to the middle",SetMore());Tabs[3]=Wrap();Tabs[4]=Body();Tabs[5]=Saved();}
  static BenchRow[] Before(BenchRow[] l,string label,BenchRow[] more){int at=l.Length;for(int i=0;i<l.Length;i++)if(l[i].Label==label){at=i;break;}BenchRow[] o=new BenchRow[l.Length+more.Length];Array.Copy(l,o,at);Array.Copy(more,0,o,at,more.Length);Array.Copy(l,at,o,at+more.Length,l.Length-at);return o;}
  // The rest of what makes two builds the same (Same).
  static bool SameMore(RmBuild a,RmBuild b){return a.Tyre==b.Tyre&&a.Height==b.Height&&a.Damp==b.Damp&&a.Lock==b.Lock&&a.Wing==b.Wing&&a.Press==b.Press&&a.Look.Same(b.Look);}
  static int SwatchOf(float h,float s,float v){for(int i=0;i<Swatches.Length;i++){Vector3 q=Swatches[i];if(Math.Abs(q.x-h)<.006f&&Math.Abs(q.y-s)<.006f&&Math.Abs(q.z-v)<.006f)return i;}return -1;}
  // The colour the strips of tab t are for.
  public Vector3 Mixing(int t){RmLook l=Draft.Look;if(t!=3)return new Vector3(Draft.Hue,Draft.Sat,Draft.Val);return new Vector3(l[C(0)],l[C(1)],l[C(2)]);}
  Lk C(int k){return (Lk)((int)Lk.H0+Slot*3+k);}
  void Mixed(){if(Slot==0)Draft.Look[Lk.Wrap]=1f;Edits++;} // (a colour for the whole car is a wrap)
  BenchRow Of(string t,string[] names,Lk k,string hint=null,Func<bool> when=null){return Pick(t,names,()=>Draft.Look.At(k),v=>Draft.Look[k]=v,hint,when);}
  BenchRow HueOf(string t,Lk k,Func<Color> swatch,Func<bool> when){return Hue(t,()=>Draft.Look[k],v=>Draft.Look[k]=v,swatch,when);}
  static Func<Color> Neon_(Func<float> h){return ()=>Color.HSVToRGB(h(),.92f,1f);}
  BenchRow Words(string t,string hint,int most,Func<string> get,Action<string> set,Func<bool> when=null){return new BenchRow{Kind=BenchKind.Text,Label=t,Hint=hint,Most=most,Text=get,Write=s=>{set(s);Edits++;},When=when};}

  // ---- paint: light under it, smoke, headlights, horn ----
  BenchRow[] GlowMore(){Func<bool> on=()=>Draft.Glow!=2,moves=()=>Draft.Glow!=2&&Draft.Look.At(Lk.Glow)>0;return new[]{Of("What the light does",GlowRules.Names,Lk.Glow,"Drives with you: red when you brake, brighter with speed and nitro.",on),HueOf("Its second colour",Lk.GlowHue,Neon_(()=>Draft.Look[Lk.GlowHue]),()=>Draft.Glow!=2&&(Draft.Look.At(Lk.Glow)==3||Draft.Look.At(Lk.Glow)==6)),
    Slide("How fast it changes",()=>Draft.Look[Lk.GlowRate],v=>Draft.Look[Lk.GlowRate]=v,0f,1f,.1f,.5f,()=>Per(Draft.Look[Lk.GlowRate]),null,moves)};}
  BenchRow[] SmokeMore(){return new[]{Of("Its colours",new[]{"One","Two in turn","All of them"},Lk.Smoke,"Two in turn: the smoke's colour and the light's under the car.")};}
  BenchRow[] Lamps(){return new[]{Head("Headlights",Ic.Eye),new BenchRow{Kind=BenchKind.Pick,Label="Their light",Names=RmLook.Heads,Get=()=>Draft.Look.HeadAt,Set=v=>{Draft.Look.HeadAt=Mathf.RoundToInt(v);Edits++;}},
    Head("Horn",Ic.Live),new BenchRow{Kind=BenchKind.Pick,Label="How it sounds",Names=Horns,Hint="G in the car, or press the left stick (not while you change gear yourself). Traffic just ahead pulls over a little.",Get=()=>Draft.Look.At(Lk.Horn),Set=v=>{Draft.Look[Lk.Horn]=v;Edits++;if(Honk!=null)Honk(Draft.Look.At(Lk.Horn));}}};}
  void PlainLights(){RmLook n=new RmLook(),l=Draft.Look;foreach(Lk k in new[]{Lk.Glow,Lk.GlowHue,Lk.GlowRate,Lk.Smoke,Lk.Head,Lk.HeadSat,Lk.Horn})l[k]=n[k];}

  // ---- parts: the kind of tyre ----
  BenchRow[] TyreRows(){return new[]{Head("Kind of tyre",Ic.Tyre),new BenchRow{Kind=BenchKind.Kit,Label="On its wheels",Names=RmTune.Tyres,Icon=Ic.Tyre,Tell=()=>RmTune.TyreHow[(int)Draft.Tyre],Get=()=>(int)Draft.Tyre,Set=v=>{Draft.Tyre=(RmTyre)Mathf.Clamp(Mathf.RoundToInt(v),0,RmTune.Treads-1);Edits++;},
     Due=n=>Shop.Free||Draft.HasTyre((RmTyre)n)?0:Shop.TyrePrice((RmTyre)n),Can=n=>Shop.Free||(Draft.HasTyre((RmTyre)n)?MayFit||SellsKits:SellsKits),Cant="Car shops sell those"},Note("",null,()=>LimitLine!=null?LimitLine():null),Note("A sleeper: it looks as it came and is full of race parts. Rivals don't see it coming: a win brings a quarter more REP.",()=>RmTune.Sleeper(Draft,Shop.Free))};}
  static BenchRow Note(string t,Func<bool> when,Func<string> tell){return new BenchRow{Kind=BenchKind.Note,Label=t,Tell=tell,When=()=>!string.IsNullOrEmpty(tell())&&(when==null||when())};}

  // ---- set-up: the five new ones, and one that does it all ----
  BenchRow[] SetMore(){return new[]{
    Slide("Ride height",()=>Draft.Height,v=>Draft.Height=v,-1f,1f,.1f,0f,()=>Ends(Draft.Height,"lower","as it comes","higher"),"Low holds the road better and leans less, and touches down on bumps. High takes kerbs, grass and landings."),
    Slide("Dampers",()=>Draft.Damp,v=>Draft.Damp=v,-1f,1f,.1f,0f,()=>Ends(Draft.Damp,"softer","as it comes","stiffer"),"Stiff: the body stays still and turns in at once. Soft: easier over rough ground."),
    Slide("Differential",()=>Draft.Lock,v=>Draft.Lock=v,-1f,1f,.1f,0f,()=>Ends(Draft.Lock,"open","as it comes","locked"),"Locked pulls harder out of bends and lets the tail out. Open turns in easier.",()=>Draft.Level(RmPart.Diff,true)>0),
    Slide("Wing",()=>Draft.Wing,v=>Draft.Wing=v,-1f,1f,.1f,0f,()=>Ends(Draft.Wing,"flatter","as it comes","steeper"),"Steep presses the car down in fast bends and costs top speed.",()=>RmTune.Presses(Draft,true)>0f),
    Slide("Tyre pressure",()=>Draft.Press,v=>Draft.Press=v,-1f,1f,.1f,0f,()=>Ends(Draft.Press,"softer","as it comes","harder"),"Soft tyres grip more. Hard ones roll easier, answer quicker and slide sooner."),
    Head("Set it up for me",Ic.Mind),Pick("What for",RmTune.Goals,()=>Goal,v=>Goal=v,"Tries it out on paper, with the tyres and parts that are on it or yours."),
    new BenchRow{Kind=BenchKind.Do,Label="Set it up",Icon=Ic.Check,Act=()=>{if(Fresh==null)return;RmTyre t=Draft.Tyre;Answer=RmTune.SetUp(Draft,(RmPrep)Goal,Shop.Free,Fresh);if(!MayFit&&!SellsKits&&!Shop.Free)Draft.Tyre=t;Edits++;}},Note("",null,()=>Answer)};}

  // ---- wrap ----
  BenchRow[] Wrap(){Func<bool> wrap=()=>Draft.Look.At(Lk.Wrap)==1;BenchRow strong=new BenchRow{Kind=BenchKind.Slide,Label="Strength",Strip=2,Get=()=>Draft.Look[C(1)],Set=v=>{Draft.Look[C(1)]=v;Mixed();},Shown=()=>Per(Draft.Look[C(1)])},bright=new BenchRow{Kind=BenchKind.Slide,Label="Brightness",Strip=3,Get=()=>Draft.Look[C(2)],Set=v=>{Draft.Look[C(2)]=v;Mixed();},Shown=()=>Per(Draft.Look[C(2)])};
   return new[]{Note("Nothing can be drawn on this model: its shape can't be read, or it is a motorcycle. Paint and lights still work.",()=>NoSkin),Note("Drawing on cars is switched off, so it won't show. The last line here turns it on.",()=>Shows!=null&&Shows()==0),
    Note("",null,StyleLine),
    Head("Whole car",Ic.Paint),Pick("Under the design",new[]{"Its paint","A wrap"},()=>Draft.Look.At(Lk.Wrap),v=>Draft.Look[Lk.Wrap]=v,"A wrap covers all of the body, also on models whose paint can't be changed."),Of("Its finish",SkinArt.Coats,Lk.Coat,null,wrap),
    Hue("It runs into",()=>Draft.Hue2,v=>Draft.Hue2=v,()=>Color.HSVToRGB(Draft.Hue2,Mathf.Max(.55f,Draft.Sat),Mathf.Max(.35f,Draft.Val)),()=>wrap()&&Draft.Look.At(Lk.Coat)==3),
    Head("Design",Ic.Star),Of("Drawn on it",SkinArt.Designs,Lk.Design),Of("And under that",SkinArt.Designs,Lk.Second,"In the third colour."),
    Head("Colours",Ic.Paint),Pick("Which one",Slots,()=>Slot,v=>Slot=v,"Car: the wrap. First and second: the design. Third: the second design, names and bare numbers."),
    new BenchRow{Kind=BenchKind.Colours,Label="Ready-mixed",Get=()=>SwatchOf(Draft.Look[C(0)],Draft.Look[C(1)],Draft.Look[C(2)]),Set=v=>{Vector3 s=Swatches[Mathf.Clamp(Mathf.RoundToInt(v),0,Swatches.Length-1)];Draft.Look[C(0)]=s.x;Draft.Look[C(1)]=s.y;Draft.Look[C(2)]=s.z;Mixed();}},
    new BenchRow{Kind=BenchKind.Slide,Label="Mix your own",Strip=1,Step=.02f,Get=()=>Draft.Look[C(0)],Swatch=()=>Draft.Look.Col(Slot),Set=v=>{RmLook l=Draft.Look;l[C(0)]=v;if(l[C(1)]<.05f)l[C(1)]=.85f;if(l[C(2)]<.15f)l[C(2)]=.8f;Mixed();}},strong,bright,
    Head("Number and names",Ic.Pencil),
    new BenchRow{Kind=BenchKind.Text,Label="Start number",Hint="None",Most=3,Text=()=>Draft.Look.At(Lk.Number)<0?"":Draft.Look.At(Lk.Number).ToString(System.Globalization.CultureInfo.InvariantCulture),Write=s=>{int n=-1;foreach(char c in s??"")if(c>='0'&&c<='9'&&n<100)n=Math.Max(0,n)*10+(c-'0');Draft.Look[Lk.Number]=n;Edits++;},
     Turn=w=>{int n=Draft.Look.At(Lk.Number),to=Mathf.Clamp(n+w,-1,999);if(to==n)return false;Draft.Look[Lk.Number]=to;Edits++;return true;},Act=()=>{Draft.Look[Lk.Number]=1+(Draft.Look.At(Lk.Number)+38)%99;Edits++;}},
    Of("How it stands",SkinArt.Rounds,Lk.Round,null,()=>Draft.Look.At(Lk.Number)>=0),Words("Number plates","As they come",8,()=>Draft.Look.Plate,s=>Draft.Look.Plate=RmLook.Words(s,8)),Words("Over the windows","Your name, or none",14,()=>Draft.Look.Door,s=>Draft.Look.Door=RmLook.Words(s,14)),
    Head("Windows",Ic.Eye),Of("Tint",SkinArt.Tints,Lk.Tint),HueOf("Its colour",Lk.TintHue,()=>Color.HSVToRGB(Draft.Look[Lk.TintHue],Draft.Look[Lk.TintHue]>0f?.7f:0f,.5f),()=>Draft.Look.At(Lk.Tint)>0),
    Head("All of it",Ic.Star),new BenchRow{Kind=BenchKind.Do,Label="Surprise me",Icon=Ic.Refresh,Act=()=>{Surprise(Draft,unchecked(Edits*7919+Environment.TickCount));Edits++;}},
    new BenchRow{Kind=BenchKind.Do,Label="Take it all off",Icon=Ic.Minus,Act=()=>{Bare(Draft.Look);Edits++;}},
    new BenchRow{Kind=BenchKind.Pick,Label="Drawn on cars",Names=ShowNames,When=()=>Shows!=null,Hint="For a slow computer, or if a wrap flickers on yours.",Get=()=>Shows!=null?Shows():2,Set=v=>{if(Show!=null)Show(Mathf.RoundToInt(v));Edits++;}}};}
  public static readonly string[] ShowNames={"On none","On mine","On everybody's"};
  string StyleLine(){int p=RmTune.Style(Draft);return "Style "+p+" of 100: "+RmTune.StyleWord(p)+(p<70?". From 70 on, crowds cheer for it.":".");}
  static void Bare(RmLook l){RmLook n=new RmLook();for(Lk k=Lk.Wrap;k<=Lk.V3;k++)if(k!=Lk.Horn)l[k]=n[k];l.Plate=l.Door="";}
  // A look made up: colours that suit each other, a design, now and then a number. The body parts stay.
  public static void Surprise(RmBuild b,int seed){System.Random r=new System.Random(seed);RmLook l=b.Look;string plate=l.Plate,door=l.Door;Bare(l);l.Plate=plate;l.Door=door;float h=(float)r.NextDouble(),way=new[]{.5f,.333f,.04f,.5f}[r.Next(4)];bool dark=r.Next(4)==0,light=!dark&&r.Next(5)==0;l[Lk.Wrap]=1f;l[Lk.Coat]=r.Next(5);l[Lk.H0]=h;l[Lk.S0]=light?.04f:dark?.4f:.75f+.2f*(float)r.NextDouble();l[Lk.V0]=light?.95f:dark?.12f:.45f+.5f*(float)r.NextDouble();
   l[Lk.Design]=1+r.Next(SkinArt.Designs.Length-1);bool plain=!light&&r.Next(3)==0;l[Lk.H1]=Mathf.Repeat(h+way,1f);l[Lk.S1]=plain?0f:.9f;l[Lk.V1]=light?.6f:.96f;l[Lk.H2]=Mathf.Repeat(h+way*.5f,1f);l[Lk.S2]=.85f;l[Lk.V2]=1f;l[Lk.H3]=0f;l[Lk.S3]=0f;l[Lk.V3]=dark?.92f:.05f;if(r.Next(4)==0)l[Lk.Second]=new[]{3,7,5}[r.Next(3)];if(r.Next(2)==0){l[Lk.Number]=1+r.Next(99);l[Lk.Round]=r.Next(4);}l[Lk.Tint]=r.Next(5);}

  // ---- body ----
  BenchRow[] Body(){Func<bool> can=()=>!NoKit;List<BenchRow> l=new List<BenchRow>{Note("A motorcycle wears no body parts.",()=>NoKit),Note("They come off in a hard crash, and are back with the next repair.",can),Note("The ones you have are changed here. More are sold at the car shops.",()=>!NoKit&&!SellsKits&&!Shop.Free)};for(int i=0;i<RmLook.Kits;i++){int p=i;Lk k=(Lk)(RmLook.KitFrom+p);l.Add(new BenchRow{Kind=BenchKind.Kit,Label=RmTune.Kits[p],Names=RmTune.KitNames[p],Icon=KitIcons[p],Tell=()=>RmTune.KitHow[p],Get=()=>Draft.Look.At(k),Set=v=>{Draft.Look[k]=v;Working_=p;Edits++;},Due=n=>Shop.Free||Draft.HasKit(p,n)?0:Shop.KitPrice(p,n),Can=n=>Shop.Free||SellsKits||Draft.HasKit(p,n),Cant="Car shops sell those",When=can});}
   Fitting(l,can);l.Add(Head("Their color",Ic.Paint,can));l.Add(Of("Bumpers and fenders",new[]{"As the car","Carbon","My own"},Lk.BodyIs,null,can));l.Add(Of("Wing, front and sides",new[]{"Carbon","As the car","My own"},Lk.KitIs,null,can));l.Add(Swatched(Lk.KitIs,2,Lk.KitH,()=>!NoKit&&(Draft.Look.At(Lk.KitIs)==2||Draft.Look.At(Lk.BodyIs)==2)));l.Add(Of("Rims",new[]{"Chrome","Black","As the car","My own"},Lk.RimIs,null,()=>!NoKit&&Draft.Look.At(Lk.Wheels)>0));l.Add(Swatched(Lk.RimIs,3,Lk.RimH,()=>!NoKit&&Draft.Look.At(Lk.Wheels)>0&&Draft.Look.At(Lk.RimIs)==3));
   // v34: blades that turn by themselves
   l.Add(Head("Spinning rims",Ic.Tyre,can));l.Add(new BenchRow{Kind=BenchKind.Kit,Label="Spinners",Names=RmSpin.Names,Icon=Ic.Wheel,Tell=()=>"They turn on a bearing of their own and go on turning after you have stopped. On any wheel, your car's own ones too. Looks only.",Get=()=>Draft.Look.At(Lk.Spin),Set=v=>{Draft.Look[Lk.Spin]=v;Edits++;},Due=n=>Shop.Free||Draft.HasSpin(n)?0:Shop.SpinPrice(n),Can=n=>Shop.Free||SellsKits||Draft.HasSpin(n),Cant="Car shops sell those",When=can});
   Func<bool> spin=()=>!NoKit&&Draft.Look.At(Lk.Spin)>0;l.Add(Of("Spinner color",new[]{"Chrome","Black","As the car","My own"},Lk.SpinIs,null,spin));l.Add(Swatched(Lk.SpinIs,3,Lk.SpinH,()=>spin()&&Draft.Look.At(Lk.SpinIs)==3));
   l.Add(new BenchRow{Kind=BenchKind.Do,Label="Take them all off",Icon=Ic.Minus,When=can,Act=()=>{for(int i=0;i<RmLook.Kits;i++)Draft.Look[(Lk)(RmLook.KitFrom+i)]=0f;Draft.Look[Lk.Spin]=0f;Edits++;}});l.Add(new BenchRow{Kind=BenchKind.Do,Label="Take off what isn't paid for",Icon=Ic.Refresh,When=()=>{if(Shop.Free||NoKit)return false;for(int i=0;i<RmLook.Kits;i++)if(!Draft.HasKit(i,Draft.Kit(i,true)))return true;return !Draft.HasSpin(Draft.Spin(true));},Act=()=>{for(int i=0;i<RmLook.Kits;i++)Draft.Look[(Lk)(RmLook.KitFrom+i)]=Draft.Kit(i,false);Draft.Look[Lk.Spin]=Draft.Spin(false);Edits++;}});return l.ToArray();}
  static readonly Ic[] KitIcons={Ic.Flag,Ic.Up,Ic.Down,Ic.Road,Ic.Home,Ic.Wheel,Ic.Live,Ic.Down,Ic.Down,Ic.Wheel,Ic.Down};
  // v25 (user: "make it possible to adjust the position of each part"): one part at a time, the one last chosen; kept with this car.
  public int Working_;public bool Moving;public Func<string> Eye; // Moving: it is moved about in the picture (GarageMove.cs). Eye: what the detector says about this car
  void Fitting(List<BenchRow> l,Func<bool> can){l.Add(Head("Fit a part to this car",Ic.Gear,can));l.Add(Note("",can,()=>Eye!=null?Eye():""));l.Add(Pick("Part",RmKitBook.KindNames,()=>Working_,v=>Working_=Mathf.Clamp(v,0,RmKitBook.Kinds-1),"Each part is laid on this car's own shape. Move it where you like it better: it is remembered for this car only.",can));Func<bool> on=()=>!NoKit&&Draft.Look.At((Lk)(RmLook.KitFrom+Working_))>0;
   Func<int> sits=()=>RmKitBook.Sits(Draft.Look,Working_);Func<bool> bends=()=>on()&&Working_!=RmKitBook.Wheels&&Working_!=RmKitBook.Pipes;l.Add(new BenchRow{Kind=BenchKind.Flip,Label="Move it on the car",Hint="Drag the part in the picture, with Shift up and down. Arrows: a centimeter at a time. Page Up and Page Down: height. [ and ]: size. Comma and period: tilt. Home: fit it anew. Enter: done.",When=can,Get=()=>Moving?1f:0f,Set=v=>{Moving=v>.5f;Edits++;}});
   l.Add(Pick("How it sits",new[]{"Follows the body","Keeps its own shape"},sits,v=>Draft.Look[(Lk)((int)Lk.Sit+Working_)]=v,"Following, the part bends with the car it lies on.",()=>bends()&&sits()<RmFitter.Before));l.Add(Note("This one stands where you moved it before cars were measured. \"Fit it to the car for me\" lays it on the car anew.",()=>on()&&sits()==RmFitter.Before));
   l.Add(Note("There is no part of this kind on the car.",()=>!NoKit&&!on()));for(int i=0;i<RmKitBook.Ways;i++){int w=i;Func<int> at=()=>(int)Lk.Shift+Working_*RmKitBook.Ways+w;/* (its words change with the part: one line for each that can be) */
     foreach(string name in WayNames(w)){string own=name;l.Add(Slide(own,()=>Draft.Look.V[at()],v=>Draft.Look[(Lk)at()]=v,-1f,1f,.02f,0f,()=>RmKitBook.Shown(Working_,w,Draft.Look.V[at()]),null,()=>on()&&RmKitBook.Has(Working_,w)&&RmKitBook.WayName(Working_,w)==own));}}
   l.Add(new BenchRow{Kind=BenchKind.Do,Label="Fit it to the car for me",Icon=Ic.Refresh,When=()=>on()&&(RmKitBook.Moved(Draft.Look,Working_)||sits()!=0),Act=()=>{RmKitBook.Home(Draft.Look,Working_);Edits++;}});
   l.Add(new BenchRow{Kind=BenchKind.Do,Label="Fit every part for me",Icon=Ic.Car,When=()=>{if(NoKit)return false;for(int i=0;i<RmKitBook.Kinds;i++)if(i!=Working_&&Draft.Look.At((Lk)(RmLook.KitFrom+i))>0&&(RmKitBook.Moved(Draft.Look,i)||RmKitBook.Sits(Draft.Look,i)!=0))return true;return false;},Act=()=>{for(int i=0;i<RmKitBook.Kinds;i++)RmKitBook.Home(Draft.Look,i);Edits++;}});}
  static List<string> WayNames(int way){List<string> l=new List<string>();for(int k=0;k<RmKitBook.Kinds;k++){string n=RmKitBook.WayName(k,way);if(RmKitBook.Has(k,way)&&!l.Contains(n))l.Add(n);}return l;}
  BenchRow Swatched(Lk kind,int own,Lk hue,Func<bool> when){Lk s=(Lk)((int)hue+1),v=(Lk)((int)hue+2);return new BenchRow{Kind=BenchKind.Colours,Label="Ready-mixed",When=when,Get=()=>SwatchOf(Draft.Look[hue],Draft.Look[s],Draft.Look[v]),Set=x=>{Vector3 q=Swatches[Mathf.Clamp(Mathf.RoundToInt(x),0,Swatches.Length-1)];Draft.Look[kind]=own;Draft.Look[hue]=q.x;Draft.Look[s]=q.y;Draft.Look[v]=q.z;Edits++;}};}

  // ---- saved ----
  void Told(string s){if(Say!=null)Say(s);}
  void Kept(){Tabs[5]=Saved();if(Stored!=null)Stored();}
  void Keep(List<KeyValuePair<string,string>> l,string text,string what){string n=RmGarage.Named(KeepName);if(n.Length==0){int i=1;do n=what+" "+i++;while(l.Exists(q=>string.Equals(q.Key,n,StringComparison.OrdinalIgnoreCase))&&i<99);}bool known=l.Exists(q=>string.Equals(q.Key,n,StringComparison.OrdinalIgnoreCase));if(!RmGarage.Put(l,n,text)){Told("No room for more: delete one first");return;}KeepName="";Told(known?n+" was replaced":"Saved as "+n);Kept();}
  BenchRow Line(List<KeyValuePair<string,string>> l,KeyValuePair<string,string> k,bool look){BenchRow r=new BenchRow{Kind=BenchKind.Saved,Label=k.Key,Dots=look?RmStyles.Dots(k.Value):null};r.Turn=w=>{bool a=w>0;if(r.Arm==a)return false;r.Arm=a;return true;};
   r.Act=()=>{if(r.Arm){l.RemoveAll(q=>q.Key==k.Key);Told(k.Key+" is gone");Kept();return;}if(look)RmStyles.Put(k.Value,Draft);else RmStyles.PutPrep(k.Value,Draft);Edits++;bool off=Unsold();Told(k.Key+(off?" is on, without what you don't have: car shops sell it":Cost>0?" is on, but some of it has to be paid for":" is on"));};return r;}
  public BenchRow[] Saved(){List<BenchRow> o=new List<BenchRow>{Words("Name for what you save","A name, or leave it empty",24,()=>KeepName,s=>KeepName=s??""),Head("Looks",Ic.Paint),new BenchRow{Kind=BenchKind.Do,Label="Save this look",Icon=Ic.Plus,Act=()=>Keep(Shop.Styles,RmStyles.Pack(Draft),"Look")}};
   foreach(KeyValuePair<string,string> k in Shop.Styles)o.Add(Line(Shop.Styles,k,true));o.Add(Note("Beat a boss of the racing scene and the look of their car is added here.",()=>Shop.Styles.Count<3));
   o.Add(new BenchRow{Kind=BenchKind.Do,Label="Copy this look as text",Icon=Ic.PopOut,Act=()=>{if(Copy_!=null)Copy_(RmStyles.Code(Draft));Told("Copied: send it to a friend");}});
   o.Add(new BenchRow{Kind=BenchKind.Do,Label="Paste a look",Icon=Ic.Down,Act=()=>{string t;if(!RmStyles.FromCode(Paste_!=null?Paste_():null,out t)){Told("There is no look in what you copied");return;}RmStyles.Put(t,Draft);Edits++;bool off=Unsold();Told(off?"It is on, without the body parts you don't have: car shops sell them":Cost>0?"It is on, but its body parts have to be paid for":"It is on");}});
   o.Add(Head("Set-ups",Ic.Gauge));o.Add(new BenchRow{Kind=BenchKind.Do,Label="Save this set-up",Icon=Ic.Plus,Act=()=>Keep(Shop.Preps,RmStyles.Prep(Draft),"Set-up")});foreach(KeyValuePair<string,string> k in Shop.Preps)o.Add(Line(Shop.Preps,k,false));o.Add(Note("Looks and set-ups fit every car you have.",null));return o.ToArray();}
 }
}
