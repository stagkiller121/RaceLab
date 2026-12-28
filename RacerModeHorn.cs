using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: horns, and a turbo that is heard: it whistles as it wakes and lets go with a hiss when you lift off. The sounds are made
 // on another thread the first time they are wanted; played on the main one.
 internal static class RmHorns {
  const int Rate=22050;public const int Kinds=8;static GameObject go;static AudioSource horn,whistle,hiss;static AudioClip whistleClip,hissClip;static readonly AudioClip[] clips=new AudioClip[Kinds];static readonly float[][] made=new float[Kinds+2][];static volatile bool ready;static bool asked;static int errors,wanted=-1;static float wantedTill,was,rested;
  // ---- how they sound ---- (pure: any thread)
  static float Reed(float p){p-=Mathf.Floor(p);return .55f*Mathf.Sin(6.2831853f*p)+.3f*Mathf.Sin(12.566371f*p)+.2f*Mathf.Sin(18.849556f*p)+.12f*Mathf.Sin(31.415927f*p);}
  static float Swell(float t,float all){return Mathf.Clamp01(t*45f)*Mathf.Clamp01((all-t)*22f);}
  public static float[] Make(int kind){float all=kind==5?1.15f:kind==6?.34f:kind==7?1.2f:kind==3?1f:.65f;int n=(int)(Rate*all);float[] d=new float[n];float a=0f,b=0f,c=0f;for(int i=0;i<n;i++){float t=i/(float)Rate,x,s=Swell(t,all);switch(kind){
     case 1:a+=233f/Rate;b+=294f/Rate;x=Reed(a)+Reed(b);break;
     case 2:{bool two=t%.32f>.16f;a+=(two?587f:440f)/Rate;x=1.5f*Reed(a);break;}
     case 3:a+=146f/Rate;b+=185f/Rate;c+=220f/Rate;x=.8f*(Reed(a)+Reed(b)+Reed(c));break;
     case 4:{float f=t<.22f?Mathf.Lerp(260f,620f,t/.22f):Mathf.Lerp(620f,240f,(t-.22f)/.43f);a+=f/Rate;x=1.6f*Reed(a)*(.75f+.25f*Mathf.Sin(t*180f));break;}
     case 5:{int k=Math.Min(5,(int)(t/.17f));float f=new[]{523f,523f,659f,784f,659f,784f}[k],u=k<5?t-k*.17f:t-.85f;a+=f/Rate;x=1.4f*Reed(a)*Mathf.Clamp01(u*60f)*(k<5?Mathf.Clamp01((.17f-u)*40f):1f);break;}
     case 6:{float u=t%.17f;a+=(1500f+2200f*u)/Rate;x=1.2f*Mathf.Sin(6.2831853f*(a-Mathf.Floor(a)))*Mathf.Clamp01(u*80f)*Mathf.Clamp01((.09f-u)*60f);break;}
     case 7:{float f=620f+520f*Mathf.Abs(Mathf.Sin(t*Mathf.PI/.4f));a+=f/Rate;x=1.3f*Reed(a);break;}
     default:a+=415f/Rate;b+=494f/Rate;x=Reed(a)+Reed(b);break;}
    d[i]=Mathf.Clamp(x*s*.42f,-1f,1f);}return d;}
  // One second of a whistle that joins up with itself: whole waves only, and a little air.
  public static float[] Whistle(){float[] d=new float[Rate];System.Random r=new System.Random(11);float air=0f;for(int i=0;i<d.Length;i++){float t=i/(float)Rate;air+=((float)r.NextDouble()*2f-1f-air)*.5f;d[i]=.5f*Mathf.Sin(6.2831853f*((1800f*t)%1f))+.22f*Mathf.Sin(6.2831853f*((2417f*t)%1f))+.18f*air*Mathf.Sin(Mathf.PI*t);}return d;}
  public static float[] Hiss(){float[] d=new float[(int)(Rate*.42f)];System.Random r=new System.Random(12);float low=0f;for(int i=0;i<d.Length;i++){float t=i/(float)d.Length,w=(float)r.NextDouble()*2f-1f;low+=(w-low)*.35f;d[i]=(w-low)*.8f*Mathf.Clamp01(t*30f)*Mathf.Exp(-4.5f*t)*(1f+.35f*Mathf.Sin(t*70f))*Mathf.Clamp01((1f-t)*8f);}return d;}
  // The whistle's pitch and loudness. spool 0-1 (.2 asleep), gas 0-1.
  public static float Pitch(float spool){return .55f+.75f*Mathf.Clamp01(spool);}public static float Loud(float spool,float gas){return Mathf.Clamp01((spool-.25f)/.75f)*(.25f+.75f*Mathf.Clamp01(gas));}
  // Whether it lets go now: the throttle was down with the turbo awake, and is up.
  public static bool LetsGo(float gasWas,float gas,float spool){return gasWas>.55f&&gas<.25f&&spool>.7f;}

  internal static void Warm(){if(asked)return;asked=true;System.Threading.ThreadPool.QueueUserWorkItem(delegate{try{for(int i=0;i<Kinds;i++)made[i]=Make(i);made[Kinds]=Whistle();made[Kinds+1]=Hiss();ready=true;}catch(Exception){}});}
  static AudioSource Source(bool loop){AudioSource s=go.AddComponent<AudioSource>();s.loop=loop;s.spatialBlend=0f;s.playOnAwake=false;return s;}
  static AudioClip Clip(string name,float[] d){AudioClip c=AudioClip.Create(name,d.Length,1,Rate,false);c.SetData(d,0);return c;}
  static bool Up(){Warm();if(!ready)return false;if(go!=null)return true;if(errors>4)return false;try{go=new GameObject("RaceLab horns");Camera cam=Camera.main;if(cam!=null)go.transform.SetParent(cam.transform,false);horn=Source(false);hiss=Source(false);whistle=Source(true);whistleClip=Clip("turbo",made[Kinds]);hissClip=Clip("turbo lets go",made[Kinds+1]);for(int i=0;i<Kinds;i++)clips[i]=Clip("horn "+i,made[i]);whistle.clip=whistleClip;whistle.volume=0f;whistle.Play();return true;}
   catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Horns: "+ex.Message);Stop();return false;}}
  static float Master{get{float m=1f;try{m=ColossalFramework.Singleton<AudioManager>.instance.MasterVolume;}catch(Exception){}return RmSound.Volume*m;}}
  // One press: true when it sounds (not twice at once).
  internal static bool Honk(int kind){if(!Up()||Time.unscaledTime<rested)return false;kind=Mathf.Clamp(kind,0,Kinds-1);horn.Stop();horn.clip=clips[kind];horn.volume=.55f*Master;horn.Play();rested=Time.unscaledTime+Mathf.Min(.5f,clips[kind].length);return true;}
  // Chosen in the garage: heard at once, or as soon as it is made (whoever is on: Tick, or the garage's own frame).
  internal static void Try(int kind){rested=0f;if(!Honk(kind)){wanted=kind;wantedTill=Time.unscaledTime+3f;}}
  internal static void Late(){if(wanted<0)return;if(Time.unscaledTime>wantedTill){wanted=-1;return;}if(ready){int k=wanted;wanted=-1;Honk(k);}}
  // The player's turbo, every frame driven. lag: seconds its turbo needs (0: it has none).
  internal static void Turbo(float lag,float spool,float gas,float dt){if(lag<=0f&&(go==null||whistle==null||whistle.volume<=0f)){was=gas;return;}if(!Up())return;float v=lag>0f?.09f*Loud(spool,gas)*Master*Mathf.Clamp(lag/.6f,.4f,1f):0f;whistle.volume=Mathf.MoveTowards(whistle.volume,v,dt*.5f);whistle.pitch=Pitch(spool);if(lag>0f&&LetsGo(was,gas,spool)){hiss.PlayOneShot(hissClip,.3f*Master);was=gas;}else was=Mathf.Max(gas,was-dt*3f);}
  internal static void Quiet(){if(whistle!=null)whistle.volume=0f;}
  internal static void Stop(){if(go!=null)UnityEngine.Object.Destroy(go);go=null;horn=whistle=hiss=null;for(int i=0;i<Kinds;i++){if(clips[i]!=null)UnityEngine.Object.Destroy(clips[i]);clips[i]=null;}if(whistleClip!=null)UnityEngine.Object.Destroy(whistleClip);if(hissClip!=null)UnityEngine.Object.Destroy(hissClip);whistleClip=hissClip=null;wanted=-1;}

  // ---- who hears it ---- cars just ahead in the player's lane or beside it, going the same way
  public static bool Hears(Vector3 from,Vector3 way,Vector3 at,Vector3 its){Vector3 d=at-from;if(Math.Abs(d.y)>3f)return false;float a=d.x*way.x+d.z*way.z,s=d.x*way.z-d.z*way.x;return a>2f&&a<25f&&Math.Abs(s)<2.6f&&its.x*way.x+its.z*way.z>.5f*Mathf.Sqrt(its.x*its.x+its.z*its.z)&&its.x*its.x+its.z*its.z>.25f;}
  // On the simulation's thread: the next points it steers for go a little to the side; it is back in its lane by itself once they are behind it (about three seconds).
  public const float Over=.8f;
  internal static void Aside(ushort id,VehicleInfo info,float side){Vehicle[] all=VehicleManager.instance.m_vehicles.m_buffer;if((all[id].m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned))!=(Vehicle.Flags.Created|Vehicle.Flags.Spawned)||(all[id].m_flags&(Vehicle.Flags.Stopped|Vehicle.Flags.Emergency2|Vehicle.Flags.WaitingPath))!=0||!ReferenceEquals(all[id].Info,info)||RmHooks.Hidden[id])return;Vehicle.Frame f=all[id].GetLastFrameData();Vector3 r=f.m_rotation*Vector3.right*(side*Over);Vector4 o=new Vector4(r.x,0f,r.z,0f);all[id].m_targetPos0+=o;all[id].m_targetPos1+=o;all[id].m_targetPos2+=o;all[id].m_targetPos3+=o;}
 }
}
