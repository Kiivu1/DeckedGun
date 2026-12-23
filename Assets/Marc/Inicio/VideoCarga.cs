using System;
using UnityEngine;
using UnityEngine.Video;

// Clip para la pantalla de carga entre mapas. El vídeo no lleva sonido: suenan los del juego en su momento,
// así respetan el volumen de los ajustes.
[CreateAssetMenu(fileName = "VideoCarga", menuName = "DeckedGun/Video de carga")]
public class VideoCarga : ScriptableObject
{
    [Serializable]
    public struct Aviso
    {
        [Min(0f)] public float segundo;
        public SoundData sonido;
    }

    public VideoClip clip;
    public Aviso[] sonidos;               // Ordenados por segundo
}
