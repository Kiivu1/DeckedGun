using UnityEngine;

// Carta de mapa. Las normales salen al azar al acabar cada ronda para elegir el siguiente mapa.
// Las bonus se compran en la tienda (su precio es cardValue), se guardan y se usan cuando quieras.
// Se crea con: clic derecho ▸ Create ▸ Cards ▸ Mapa.
[CreateAssetMenu(fileName = "CardMapa", menuName = "Cards/Mapa")]
public class CardMapa : CardItem
{
    public string escena;        // Nombre de la escena del mapa (tiene que estar en Build Settings)
    public bool esBonus = false; // Las bonus no salen al azar: hay que comprarlas en la tienda
}
