# Audio sources

- `door_open.wav` and `door_close.wav`: Rudmer_Rotteveel, “Creaky Door Slow 01” and “Creaky Door Closing Slowly”, Freesound IDs 590947 and 590950. CC0.
- `window_open.wav` and `window_close.wav`: soundofsong, “door creak 1”, Freesound ID 647646. CC0. The close cue is the recorded creak reversed and shortened for a window.
- `passos_corredor_fonte.mp3` and `Resources/Ermo/Audio/passos_escola.wav`: freesound_community, “footsteps in a hallway”, Freesound ID 47842. The source is a continuous hallway walk; `passos_escola.wav` is one step extracted around 7.0 s, trimmed, faded and leveled for the school corridor.
- `zumbido_neon_fonte.mp3` and `Resources/Ermo/Audio/zumbido_luz.wav`: freesound_community, “neon light high pitch”, Freesound ID 7058. The loop is trimmed, crossfaded at the seam, normalized and converted to mono PCM.
- `pisca_luz_fonte.mp3`, `Resources/Ermo/Audio/crepitacao_luz.wav` and `estalo_luz.wav`: freesound_community, “flickering light”, Freesound ID 90411. The loop is trimmed and crossfaded; the zap is one crackle excerpt from the same recording.
- `sirene_escola_fonte.mp3` and `Resources/Ermo/Audio/sino_escola.wav`: school siren recording supplied for the phase. The first 5 seconds are trimmed, faded at the end and leveled for the bell cue.

The school light sounds fall back to `SchoolLightAudio` synthesis if the WAV files are absent.

The game clips are trimmed, leveled, and converted from the Freesound preview audio to mono PCM WAV.
