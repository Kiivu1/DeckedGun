using UnityEngine;

// Datos de un mapa: su nombre y su escena. El orden en que se juegan está en SelectorMapas.
// Se crea con: clic derecho ▸ Create ▸ Cards ▸ Mapa.
[CreateAssetMenu(fileName = "CardMapa", menuName = "Cards/Mapa")]
public class CardMapa : CardItem
{
    public string escena;        // Nombre de la escena del mapa (tiene que estar en Build Settings)
}
