
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections.Generic;

public class InventoryCard : MonoBehaviour
{
    [Header("Cards")]
    public List<CardWeapon> cardW = new List<CardWeapon>();    // Data of current cards the player has (shop items)
    private List<CardInst> cardDeck = new List<CardInst>();    // Copied runtime cards with their own current Ammo

    public CardWeapon cardBase; // Fallback weapon when deck is empty
    private CardInst cardBaseInst; // El arma base también tiene su propio cargador


    [Header("Reload")]
    [SerializeField] private float maxReloadTimer;   // Duración de la recarga en curso (el tiempoRecarga del arma)
    [SerializeField] private float currReloadTimer;  // Segundos que le quedan a la recarga en curso


    [Header("Debug")]
    public TMP_Text txt;
    public CardWeapon debugCard;




    // Posición del mazo del arma que se está usando (0 = primera casilla). Se cambia con las teclas 1-9
    private int armaElegida = 0;

    // Arma que se está recargando ahora mismo (null si no se está recargando)
    private CardInst cartaRecargando;

    // Balas de reserva de cada tipo de munición. Las comparten todas las armas de ese tipo
    private readonly Dictionary<TipoMunicion, int> municion = new Dictionary<TipoMunicion, int>();

    // Cartas del mazo (solo lectura). La usa la barra de inventario para dibujarlas
    public IReadOnlyList<CardInst> Mazo => cardDeck;
    public int ArmaElegida => armaElegida;
    public CardInst CardBaseInst => cardBaseInst;

    // Recarga: para que la barra pueda mostrarla
    public bool Recargando => cartaRecargando != null;
    public float ProgresoRecarga => Recargando && maxReloadTimer > 0f ? 1f - currReloadTimer / maxReloadTimer : 0f;

    void Start()
    {
        SyncDeck();
        if (cardBase != null) cardBaseInst = new CardInst(cardBase);
    }

    // ---------- Munición de reserva ----------

    // Balas de reserva que hay de ese tipo
    public int GetMunicion(TipoMunicion tipo)
    {
        return municion.TryGetValue(tipo, out int balas) ? balas : 0;
    }

    public void AnadirMunicion(TipoMunicion tipo, int balas)
    {
        if (balas <= 0) return;
        municion[tipo] = GetMunicion(tipo) + balas;
    }

    // Al conseguir un arma se guardan en el inventario balas para 3 recargas completas de su tipo
    void AnadirMunicionDeArma(CardWeapon arma)
    {
        if (arma == null || arma.municionInfinita) return;

        int reserveAmmo = arma.initialReserveAmmo >= 0 ? arma.initialReserveAmmo : arma.tamanoCargador * CardInst.RecargasIniciales;

        AnadirMunicion(arma.tipoMunicion, reserveAmmo);
    }

    // Se puede recargar si al cargador le falta alguna bala y hay balas de su tipo (o son infinitas)
    public bool PuedeRecargar(CardInst carta)
    {
        if (carta == null || carta.weapon == null || carta.CargadorLleno) return false;

        if (carta.weapon.weaponType == WeaponType.Boomerang)
        {
            return false;
        }

        return carta.weapon.municionInfinita || GetMunicion(carta.weapon.tipoMunicion) > 0;
    }

    // Llena el cargador con las balas que falten (como mucho maxBalas), sacándolas de la reserva de su tipo.
    // Si no hay suficientes, mete las que queden
    void LlenarCargador(CardInst carta, int maxBalas = int.MaxValue)
    {
        int faltan = Mathf.Min(carta.BalasQueFaltan, maxBalas);
        if (faltan <= 0) return;

        if (carta.weapon.municionInfinita)
        {
            carta.currAmmo += faltan;
            return;
        }

        TipoMunicion tipo = carta.weapon.tipoMunicion;
        int balas = Mathf.Min(faltan, GetMunicion(tipo));
        carta.currAmmo += balas;
        municion[tipo] = GetMunicion(tipo) - balas;
    }

    void Update()
    {
        ElegirArmaConTeclas();
        RecargarConTecla();
        ActualizarRecarga();
        UpdateUI();
    }

    // Las teclas 1-9 eligen el arma de esa casilla de la barra; la rueda del ratón (o la cruceta del mando)
    // pasa a la siguiente o a la anterior. Controles en Assets/InputSystem_Actions.inputactions
    void ElegirArmaConTeclas()
    {
        int casilla = GameInput.WeaponSlotPressed();
        if (casilla >= 0)
        {
            ElegirArma(casilla);
            return;
        }

        if (cardDeck.Count < 2) return;

        if (GameInput.NextWeapon.WasPressedThisFrame())
            ElegirArma((armaElegida + 1) % cardDeck.Count);
        else if (GameInput.PreviousWeapon.WasPressedThisFrame())
            ElegirArma((armaElegida - 1 + cardDeck.Count) % cardDeck.Count);
    }

    // Cambia al arma de esa posición, solo si hay una carta ahí
    public void ElegirArma(int posicion)
    {
        if (posicion < 0 || posicion >= cardDeck.Count || posicion == armaElegida) return;

        armaElegida = posicion;
        CancelarRecarga(); // Al cambiar de arma se pierde la recarga que estuviera en curso
        AudioManager.Play(AudioManager.Sounds.weaponSwitch);
    }

    // ---------- Recarga ----------

    // R (o el botón X del mando) recarga el arma actual
    void RecargarConTecla()
    {
        if (GameInput.Reload.WasPressedThisFrame())
        {
            Recargar();
        }
    }

    // Empieza a recargar el arma actual. No hace nada si ya está llena, si no quedan balas en la reserva
    // o si ya se está recargando
    public void Recargar()
    {
        CardInst actual = GetCurrentCard();
        if (Recargando || !PuedeRecargar(actual)) return;

        cartaRecargando = actual;
        maxReloadTimer = actual.weapon.tiempoRecarga;
        currReloadTimer = maxReloadTimer;
    }

    // Cuenta el tiempo de la recarga y, al acabar, llena el cargador.
    // Las armas que recargan de 1 en 1 (la escopeta) meten una bala cada tiempoRecarga segundos
    // y siguen hasta llenarse o quedarse sin reserva
    void ActualizarRecarga()
    {
        if (!Recargando) return;

        currReloadTimer -= Time.deltaTime;
        if (currReloadTimer > 0f) return;

        if (cartaRecargando.weapon.recargaUnoAUno)
        {
            LlenarCargador(cartaRecargando, 1);

            if (PuedeRecargar(cartaRecargando))
            {
                currReloadTimer = maxReloadTimer; // Siguiente bala
                return;
            }
        }
        else
        {
            LlenarCargador(cartaRecargando);
        }

        CancelarRecarga();
    }

    void CancelarRecarga()
    {
        cartaRecargando = null;
        currReloadTimer = 0f;
    }

    // WeaponController pregunta si se puede disparar: hace falta tener balas y no estar recargando.
    // Las armas que recargan de 1 en 1 sí pueden disparar a mitad de recarga si ya tienen alguna bala
    // (el disparo corta la recarga, como en una escopeta de verdad)
    public bool PuedeDisparar()
    {
        CardInst actual = GetCurrentCard();
        if (actual == null || actual.CargadorVacio) return false;
        return !Recargando || actual.weapon.recargaUnoAUno;
    }

    void SyncDeck()
    {
        cardDeck.Clear();
        foreach (CardWeapon weapon in cardW)
        {
            if (weapon != null)
            {
                cardDeck.Add(new CardInst(weapon));
                AnadirMunicionDeArma(weapon);
            }
        }
    }

    // Texto de la reserva de un arma: las balas de su tipo, o ∞ si son infinitas
    public string TextoReserva(CardInst carta)
    {
        if (carta == null || carta.weapon == null) return "";
        return carta.weapon.municionInfinita ? "∞" : GetMunicion(carta.weapon.tipoMunicion).ToString();
    }

    void UpdateUI()
    {
        if (txt == null) return;

        // Check cardDeck.Count instead of cardW.Count
        if (cardDeck.Count > 0)
        {
            txt.text = "";
            foreach (CardInst card in cardDeck)
            {
                if (card != null && card.weapon != null)
                {
                    // FIXED: Use '+=' so it appends all cards instead of overwriting
                    txt.text += $"{card.weapon.cardName}\nAmmo: {card.currAmmo}/{TextoReserva(card)}\n\n";
                }
            }
        }
        else if (cardBaseInst != null)
        {
            txt.text = $"{cardBase.cardName}\nAmmo: {cardBaseInst.currAmmo}/{TextoReserva(cardBaseInst)}";
        }
        else
        {
            txt.text = "No Cards";
        }
    }

    // Carta del arma actual: la elegida del mazo, o el arma base si el mazo está vacío
    public CardInst GetCurrentCard()
    {
        if (cardDeck.Count == 0)
        {
            return cardBaseInst;
        }

        armaElegida = Mathf.Clamp(
            armaElegida, 0, cardDeck.Count - 1
        );

        return cardDeck[armaElegida];
    }

 // WeaponController consulta qué arma debe disparar.
    public CardWeapon GetCurrentWeapon()
    {
        CardInst actual = GetCurrentCard();
        return actual != null ? actual.weapon : cardBase;
    }

    // WeaponController llama aquí después de crear la bala.
    // El arma ya no desaparece al vaciarse: se queda con el cargador vacío y se recarga sola
    // (si le quedan balas en la reserva)
    public void ConsumeAmmo()
    {
        CardInst actual = GetCurrentCard();
        if (actual == null || actual.weapon == null) return;

        // Disparar a mitad de una recarga de 1 en 1 la corta
        if (Recargando) CancelarRecarga();

        actual.currAmmo = Mathf.Max(0, actual.currAmmo - 1);

        // The boomerang must return before recovering its ammo.
        if (actual.weapon.weaponType == WeaponType.Boomerang)
        {
            return;
        }

        if (actual.CargadorVacio)
        {
            // El arma ya no desaparece: suena el aviso de cargador vacío y se recarga sola
            AudioManager.Play(AudioManager.Sounds.cardDepleted);
            Recargar();
        }
    }

    // Añade una carta al mazo con la munición llena. La usa la tienda
    public void AnadirCarta(CardWeapon carta)
    {
        if (carta == null) return;

        cardW.Add(carta);
        cardDeck.Add(new CardInst(carta));
        AnadirMunicionDeArma(carta);
    }

    // Al continuar una partida guardada (GestorPartida): cambia el mazo y la reserva por los que había
    public void Restaurar(List<CardInst> cartas, Dictionary<TipoMunicion, int> reserva, int elegida)
    {
        CancelarRecarga();
        cardW.Clear();
        cardDeck.Clear();
        foreach (CardInst carta in cartas)
        {
            cardW.Add(carta.weapon);
            cardDeck.Add(carta);
        }

        municion.Clear();
        foreach (KeyValuePair<TipoMunicion, int> m in reserva) municion[m.Key] = m.Value;
        armaElegida = Mathf.Clamp(elegida, 0, Mathf.Max(0, cardDeck.Count - 1));
    }

    public void AddCardDebug()
    {
        AnadirCarta(debugCard);
    }
}
