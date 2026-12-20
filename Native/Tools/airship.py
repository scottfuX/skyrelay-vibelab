"""Render the original waltz '风过浮港'. Python + NumPy and local ffmpeg, no samples."""
from pathlib import Path
import subprocess
import numpy as np

rate = 32000
beat = 2 / 3
# Six eight-bar phrases. Durations are eighth notes, upper-case R is a rest.
theme = [
    "R1 D5:2 E5 F#5 A5", "B5:3 A5 F#5:2", "E5:2 B4 D5:2 E5", "F#5:4 R2",
    "G5:2 F#5 E5 D5 B4", "A4:3 B4 D5:2", "F#5:2 E5 B4 C#5 E5", "D5:4 R2",
    "A4 D5 F#5:2 E5 D5", "B4:3 D5 E5 F#5", "A5:2 G5 F#5 E5 D5", "C#5:4 R2",
    "B4:2 D5 F#5:2 A5", "G5:3 E5 D5 B4", "C#5 E5 A4:2 C#5 E5", "D5:3 R3",
    "R1 B4 C#5 D5 F#5:2", "E5:3 D5 B4:2", "G4:2 B4 C#5 D5 E5", "F#5:4 R2",
    "F#5:2 A5 G5 F#5 E5", "D5:2 B4 A4 B4 D5", "C#5:3 B4 A#4 C#5", "B4:4 R2",
    "D5 F#5 B5:2 A5 G5", "F#5:3 E5 D5:2", "E5:2 G5:2 F#5 E5", "C#5:4 R2",
    "B4 D5 G5:3 F#5", "E5:2 D5 B4 G4 B4", "A4:2 C#5 E5:2 D5", "C#5:3 R3",
    "R1 D5:2 E5 F#5 A5", "B5:3 A5 F#5:2", "E5:2 B4 D5:2 E5", "F#5:2 A4 D5 F#5 A5",
    "B5:2 A5 G5 F#5 E5", "D5:3 B4 A4 D5", "G5 F#5 E5:2 A4 C#5", "D5:4 R2",
    "F#5:3 E5 D5:2", "B4:4 R2", "E5:2 B4 D5:2 E5", "C#5:3 A4:3",
    "B4:2 G4 B4 D5:2", "A4:3 F#4 A4 D5", "E5:3 D5 C#5 A4", "R6",
]
chords = {
    'D': 'D3 A3 D4 F#4 A4', 'B': 'B2 F#3 B3 D4 F#4', 'G': 'G2 D3 B3 D4 G4',
    'A': 'A2 E3 A3 C#4 E4', 'E': 'E3 B3 E4 G4 B4', 'F': 'F#2 C#3 A3 C#4 F#4',
    'V': 'F#2 C#3 A#3 C#4 F#4', 'S': 'A2 E3 B3 D4 E4',
}
changes = 'DBGF GDSD DBGA BGAD BBGV BGVB BDEA GESA DBGF GBAD DBGA GDSA'.replace(' ', '')
length = round(len(theme)*3*beat*rate)
mix = np.zeros((length, 2))
rng = np.random.default_rng(214)


def note(at, key, span, voice, amp, pan):
    pitch = 'C C# D D# E F F# G G# A A# B'.split().index(key[:-1])+12*(int(key[-1])+1)
    f = 440*2**((pitch-69)/12)
    gate = span*beat
    t = np.arange(round((gate+(.8 if voice == 'bow' else .45))*rate))/rate
    phase = 2*np.pi*f*t
    if voice == 'wind':
        ph = phase + .31*np.sin(t*31)*np.minimum(1,t*3)-.9*(1-np.exp(-t*72))
        tone = np.sin(ph)+.19*np.sin(2*ph)+.082*np.sin(3*ph)+.027*np.sin(5*ph)
        breath = rng.standard_normal(len(t))
        tone += .021*np.convolve(breath, np.ones(9)/3, 'same')
        env = (1-np.exp(-t*29))*(.82+.18*np.cos(6*t))*np.exp(-np.maximum(0,t-gate)*18)
    elif voice == 'bow':
        ph = phase+.17*np.sin(28*t)
        tone = sum((np.sin(ph*h*1.002)+np.sin(ph*h*.998))/(2*h**1.7) for h in range(1,7))
        env = (1-np.exp(-t*4))*np.exp(-np.maximum(0,t-gate)*6)
    else:
        tone = np.sin(phase)+.46*np.sin(phase*2.002)*np.exp(-t*4)+.22*np.sin(phase*3.009)*np.exp(-t*7)
        tone += .13*np.sin(phase*5.03)*np.exp(-t*13)
        env = (1-np.exp(-t*330))*np.exp(-t*(3 if voice == 'harp' else 1.95))
    wave = tone*env*amp*np.minimum(1,(t[-1]-t)*40)
    pos = round((at*beat+rng.uniform(-.008,.008))*rate)
    mix[(np.arange(len(t))+pos)%length] += wave[:,None]*np.sqrt([1-pan,1+pan])


for bar, (phrase, chord) in enumerate(zip(theme, changes, strict=True)):
    start = bar*3
    tones = chords[chord].split()
    amt = [.9,.97,.79,.89,1,.72][bar//8]
    note(start,tones[0],2.2,'bass',.33*amt,0)
    for j in range(1,4):
        note(start+.037*j,tones[j],2.69,'bow',.112*amt,(-1)**(j+bar)*.41)
    pattern = [(1,2,3,4,3,2),(1,3,4,2,3,4),(2,1,3,4,2,3)][bar%3]
    for j,k in enumerate(pattern):
        if (bar<8 or bar>=40) and j in [1,4]:
            continue
        note(start+j*.5,tones[k],1.7,'harp',(.23 if j%2==0 else .14)*amt,-.38)
    step=0
    for token in phrase.split():
        if token.startswith('R'):
            step+=int(token[1:])
            continue
        key,_,span=token.partition(':')
        ticks=int(span or 1)
        note(start+step/2,key,.42*ticks,'wind',.245*amt,.13)
        if bar in range(32,40) and step in (0,1,4):
            note(start+step/2,key,1.2,'harp',.105,.48)
        step+=ticks
    assert step==6
    if phrase.endswith(('R2','R3','R6')):
        for j,k in enumerate([2,3,4]):
            note(start+1.5+j*.5,tones[k][:-1]+str(int(tones[k][-1])+1),1.8,'harp',.125,.55)

# Circular pre-delay and stereo reflections carry the last cadence into bar one.
for delay, gain in [(.114,.16),(.187,.14),(.3333,.145),(.502,.13),(.742,.075)]:
    mix += gain*np.roll(mix[:,::-1],round(delay*rate),axis=0)
mix=np.tanh(mix)
mix*=.79/np.max(np.abs(mix))
out = Path(__file__).resolve().parents[1]/'Assets/Skyrelay/Resources/FloatingHarbor.ogg'
print('seconds, rms, seam',length/rate,np.sqrt(np.mean(mix**2)),mix[-1]-mix[0])
subprocess.run(['ffmpeg','-loglevel','error','-y','-f','f32le','-ar',str(rate),'-ac','2','-i','-',
                '-c:a','libvorbis','-q:a','6',str(out)],input=mix.astype('<f4').tobytes(),check=True)
