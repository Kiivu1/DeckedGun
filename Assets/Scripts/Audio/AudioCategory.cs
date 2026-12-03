// Categorías de volumen. Cada una corresponde a un grupo del AudioMixer con un parámetro
// expuesto que se llama igual + "Volume" (MasterVolume, MusicVolume, SFXVolume, UIVolume).
// Para añadir otra categoría (por ejemplo Ambient): crea el grupo en el mixer, expón su volumen
// como "AmbientVolume" y añade aquí el valor.
public enum AudioCategory
{
    Master,
    Music,
    SFX,
    UI
}
