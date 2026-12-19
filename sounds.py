"""Generate a loopable filtered-noise soundscape and two price cues."""
import math, random, wave, array, sys
from pathlib import Path
rate = 22050
def write(name, samples):
    data = array.array('h', (round(32767*max(-1,min(1,v))) for v in samples))
    if sys.byteorder != 'little':
        data.byteswap()
    with wave.open(str(Path("App")/(name+".wav")), "wb") as w:
        w.setparams((1,2,rate,0,'NONE','not compressed'))
        w.writeframes(data.tobytes())

def rain():
    rng = random.Random(18)
    slow = fast = 0
    for i in range(12*rate):
        fast += .24*(rng.uniform(-1,1)-fast)
        slow += .023*(fast-slow)
        edge = min(1,i/160,(12*rate-1-i)/160)
        yield (fast-slow)*edge*(.58+.07*math.sin(math.tau*i/(6*rate)))

def note(t,hz):
    if t<0: return 0
    return .27*min(1,t*60)*math.exp(-10*t)*math.sin(math.tau*t*hz)

write("Rain",rain())
for name,a,b in [("Rise",440,660),("Fall",660,440)]:
    write(name,(note(i/rate,a)+note(i/rate-.14,b) for i in range(rate)))
