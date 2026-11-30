import math
import wave
import struct
import random
import os

SAMPLE_RATE = 44100

def write_wav(filename, samples):
    # samples: list of float between -1.0 and 1.0
    with wave.open(filename, 'w') as wav_file:
        wav_file.setnchannels(1) # mono
        wav_file.setsampwidth(2) # 16-bit
        wav_file.setframerate(SAMPLE_RATE)
        
        raw_data = bytearray()
        for s in samples:
            # clamp
            s = max(-1.0, min(1.0, s))
            val = int(s * 32767.0)
            raw_data.extend(struct.pack('<h', val))
        wav_file.writeframes(raw_data)
    print(f"Generated: {filename} ({len(samples)/SAMPLE_RATE:.2f}s)")

out_dir = r"C:\Users\deniz\Documents\Unity Projects\FPS-Shooter-Game\Assets\Audio"

# 1. Gunshot (Ateş Etme): Şiddetli patlama, gürültü + düşen bass frekansı + rezonans
def gen_gunshot():
    duration = 0.35
    total_samples = int(duration * SAMPLE_RATE)
    samples = []
    for i in range(total_samples):
        t = i / SAMPLE_RATE
        # Envelope: Ani vuruş, hızlı düşüş
        env = math.exp(-t * 22.0)
        # Transient click at start
        click = (1.0 if t < 0.005 else 0.0) * math.sin(2.0 * math.pi * 1200.0 * t)
        # Noise body (low-pass filtered appearance)
        noise = random.uniform(-1.0, 1.0) * math.exp(-t * 18.0)
        # Punch pitch drop: 280Hz -> 45Hz
        freq = 45.0 + 240.0 * math.exp(-t * 30.0)
        sine = math.sin(2.0 * math.pi * freq * t)
        
        sample = (click * 0.4 + noise * 0.5 + sine * 0.6) * env
        samples.append(sample)
    return samples

# 2. Footsteps (Yürüme - 4 farklı varyasyon): Tok adım sesi, zemin temas frekansı
def gen_footstep(pitch_mod=1.0):
    duration = 0.16
    total_samples = int(duration * SAMPLE_RATE)
    samples = []
    base_freq = 110.0 * pitch_mod
    for i in range(total_samples):
        t = i / SAMPLE_RATE
        env = math.exp(-t * 35.0)
        # Thump (low sine drop)
        freq = base_freq * math.exp(-t * 25.0)
        sine = math.sin(2.0 * math.pi * freq * t)
        # Scuff noise
        noise = random.uniform(-0.6, 0.6) * math.exp(-t * 40.0)
        sample = (sine * 0.7 + noise * 0.4) * env
        samples.append(sample)
    return samples

# 3. Crouch (Eğilme / Kalkma): Kumaş hışırtısı, yumuşak hava ve sürtünme
def gen_crouch(is_down=True):
    duration = 0.22
    total_samples = int(duration * SAMPLE_RATE)
    samples = []
    for i in range(total_samples):
        t = i / SAMPLE_RATE
        # Parabolic/smooth envelope
        env = math.sin(math.pi * (t / duration))
        # Bandpass noise
        f1 = 280.0 if is_down else 380.0
        tone = math.sin(2.0 * math.pi * f1 * t) * 0.3
        noise = random.uniform(-0.5, 0.5)
        sample = (tone + noise) * env * 0.4
        samples.append(sample)
    return samples

# 4. Fall / Land (Yere İniş & Düşme): Tok ve güçlü darbe
def gen_land(is_hard=False):
    duration = 0.4 if is_hard else 0.25
    total_samples = int(duration * SAMPLE_RATE)
    samples = []
    decay = 14.0 if is_hard else 25.0
    for i in range(total_samples):
        t = i / SAMPLE_RATE
        env = math.exp(-t * decay)
        # Heavy sub bass drop 140Hz -> 30Hz
        freq = 30.0 + (140.0 if is_hard else 80.0) * math.exp(-t * 20.0)
        sine = math.sin(2.0 * math.pi * freq * t)
        noise = random.uniform(-0.7, 0.7) * math.exp(-t * 22.0)
        sample = (sine * 0.75 + noise * (0.5 if is_hard else 0.25)) * env
        samples.append(sample)
    return samples

# 5. Hurt / Take Damage (Hasar Alma): Tok darbe, kan/kemik ve inleme vurgusu
def gen_hurt():
    duration = 0.32
    total_samples = int(duration * SAMPLE_RATE)
    samples = []
    for i in range(total_samples):
        t = i / SAMPLE_RATE
        env = math.exp(-t * 12.0)
        # Impact tone 160Hz -> 60Hz
        freq = 60.0 + 100.0 * math.exp(-t * 15.0)
        sine = math.sin(2.0 * math.pi * freq * t)
        # Flesh crunch noise
        crunch = random.uniform(-0.8, 0.8) * math.exp(-t * 25.0)
        sample = (sine * 0.6 + crunch * 0.5) * env
        samples.append(sample)
    return samples

# 6. Reload (Şarjör Yenileme - Mag Out, Mag In, Slide Pull)
def gen_reload_full():
    # 1.8 saniyelik tam reload sekansı:
    # 0.1s: Mag Release / Pull out (Click-slide)
    # 0.8s: New Mag Insert (Sharp mechanical click-lock)
    # 1.4s: Bolt / Slide Rack (Metallic sliding snap)
    duration = 1.8
    total_samples = int(duration * SAMPLE_RATE)
    samples = [0.0] * total_samples
    
    def add_click(start_time, freq, dec):
        start_idx = int(start_time * SAMPLE_RATE)
        for i in range(int(0.12 * SAMPLE_RATE)):
            idx = start_idx + i
            if idx >= total_samples: break
            t = i / SAMPLE_RATE
            env = math.exp(-t * dec)
            s = (math.sin(2.0 * math.pi * freq * t) * 0.5 + random.uniform(-0.5, 0.5) * 0.5) * env
            samples[idx] += s

    # 1. Click: Mag Out (0.15s)
    add_click(0.15, 600.0, 45.0)
    add_click(0.20, 350.0, 30.0)
    # 2. Click: Mag In (0.90s)
    add_click(0.90, 850.0, 50.0)
    add_click(0.95, 450.0, 35.0)
    # 3. Bolt Slide / Ready (1.40s)
    add_click(1.40, 1100.0, 60.0)
    add_click(1.46, 500.0, 40.0)
    
    return samples

# Dosyaları yazalım
write_wav(os.path.join(out_dir, "gunshot.wav"), gen_gunshot())
write_wav(os.path.join(out_dir, "footstep_1.wav"), gen_footstep(0.95))
write_wav(os.path.join(out_dir, "footstep_2.wav"), gen_footstep(1.05))
write_wav(os.path.join(out_dir, "footstep_3.wav"), gen_footstep(1.0))
write_wav(os.path.join(out_dir, "footstep_4.wav"), gen_footstep(1.1))
write_wav(os.path.join(out_dir, "crouch_down.wav"), gen_crouch(True))
write_wav(os.path.join(out_dir, "crouch_up.wav"), gen_crouch(False))
write_wav(os.path.join(out_dir, "land_soft.wav"), gen_land(False))
write_wav(os.path.join(out_dir, "land_hard.wav"), gen_land(True))
write_wav(os.path.join(out_dir, "hurt.wav"), gen_hurt())
write_wav(os.path.join(out_dir, "reload.wav"), gen_reload_full())
print("ALL AUDIO FILES GENERATED SUCCESSFULLY!")
