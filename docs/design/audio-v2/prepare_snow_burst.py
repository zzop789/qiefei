"""Rebuild the 0.6 second snow burst from the project wind recordings. Keep the Unity meta file."""
from pathlib import Path
import array, math, wave, sys
p=Path(__file__).resolve().parents[3]/'Assets/Qiefei/Runtime/Audio/Resources/QiefeiFieldAudio'
assert sys.byteorder == 'little'
def source(name):
 with wave.open(str(p/(name+'.wav'))) as f:
  assert f.getframerate()==24000 and f.getnchannels()==1 and f.getsampwidth()==2
  a=array.array('h',f.readframes(f.getnframes()))
  return a
def read(a,t):
 pos=t*24000;i=int(pos);u=pos-i
 return a[i]*(1-u)+a[i+1]*u
rise=source("Rise");air=source('Air');steady=source('Steady')
def taper(t):
 k=max(0,min(1,t))
 return k*k*(3-2*k)
data=[]
for i in range(14400):
 t=i/24000
 a=read(rise,1.23+t*(1.68-.45*t))
 b=read(air,.28+t*(.84+.25*t))
 c=read(steady,1.52+1.25*t)
 env=taper(t/.028)*taper((.6-t)/.47)
 data.append((.97*a+1.25*b+.66*c)*env*(.64+.36*math.exp(-((t-.086)/.077)**2)))
peak=max(abs(x) for x in data)
out=array.array('h',(int(x*22400/peak) for x in data))
with wave.open(str(p/'SnowBurst.wav'),'wb') as f:
 f.setparams((1,2,24000,14400,'NONE','not compressed'))
 f.writeframes(out.tobytes())
print(len(out),max(map(abs,out)),round(math.sqrt(sum(x*x for x in out)/len(out))))