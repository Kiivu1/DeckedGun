using UnityEngine;

// Los dibujos que comparten todos los menús. Hay uno solo, en Assets/Resources/EstiloMenus.asset: cambiándolos ahí
// cambian en todo el juego. Los usa Interfaz.
[CreateAssetMenu(fileName = "EstiloMenus", menuName = "DeckedGun/Estilo de los menús")]
public class EstiloMenus : ScriptableObject
{
    public Sprite marco;           // Ventana translúcida con triángulos en las esquinas
    public Sprite botonVerde;      // Flecha a la derecha: jugar, continuar, elegir
    public Sprite botonNaranja;    // Sin flecha: precios y lo demás
    public Sprite botonRojo;       // Flecha a la izquierda: volver, cerrar, borrar

    private static EstiloMenus actual;

    public static EstiloMenus Actual
    {
        get
        {
            if (actual == null) actual = Resources.Load<EstiloMenus>("EstiloMenus");
            return actual;
        }
    }
}
