using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode's sound (v22): walls that echo under ground, and an engine to be listened to in the garage.
 public sealed partial class RmSound {
  // Every source has an object of its own, with an echo that is off until it is wanted (a filter works on its own object's source).
  readonly AudioEchoFilter[] echo=new AudioEchoFilter[16];int echoes;float walls;
  AudioSource Walled(string name){GameObject o=new GameObject("RaceLab "+name);o.transform.SetParent(go.transform,false);AudioSource s=o.AddComponent<AudioSource>();s.playOnAwake=false;if(echoes<echo.Length){AudioEchoFilter e=o.AddComponent<AudioEchoFilter>();e.delay=85f+17f*(echoes%8);e.decayRatio=.42f;e.dryMix=1f;e.wetMix=0f;e.enabled=false;echo[echoes++]=e;}return s;}
  public void Under(float under,float dt){float w=Mathf.MoveTowards(walls,Mathf.Clamp01(under),dt*1.6f);if(w==walls||go==null)return;walls=w;for(int i=0;i<echoes;i++){AudioEchoFilter e=echo[i];if(e==null)continue;e.wetMix=.5f*w;if(e.enabled!=w>0f)e.enabled=w>0f;}}
  // The garage: up through the revs once and down again.
  const float TryTime=2f;float tryFor;int tryIs;
  public void Try(EngineVoice v){tryIs=(int)v;tryFor=TryTime;}
  void Trial(bool quiet){if(tryFor<=0f)return;if(!quiet){tryFor=0f;return;}if(mineIs!=tryIs){Put(engine,tryIs,ref mineIs);if(mineIs!=tryIs)return;} /* (still being made) */tryFor-=Time.unscaledDeltaTime;float t=TryTime-tryFor,rev=t<1.1f?Mathf.SmoothStep(.1f,.85f,(t-.25f)/.85f):Mathf.SmoothStep(.85f,.12f,(t-1.1f)/.7f);
   engine.pitch=Mathf.Lerp(EngineSound.LowPitch[tryIs],EngineSound.HighPitch[tryIs],rev);engine.volume=tryFor<=0f?0f:Master*Mathf.Lerp(.22f,.5f,rev)*Mathf.Clamp01(t*6f)*Mathf.Clamp01(tryFor*3f);}
 }
}
