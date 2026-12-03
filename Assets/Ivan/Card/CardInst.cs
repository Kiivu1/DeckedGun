
[System.Serializable]
public class CardInst
{
    // Al conseguir un arma, trae balas de reserva para este número de recargas completas.
    // Las balas de reserva no son del arma: van al inventario, según su tipo de munición
    public const int RecargasIniciales = 3;

    public CardWeapon weapon;
    public int currAmmo; // Balas que quedan en el cargador

    public CardInst(CardWeapon wp)
    {
        weapon = wp;
        if(weapon != null){currAmmo = wp.tamanoCargador;} // Empieza con el cargador lleno
    }

    // Tamaño del cargador de esta arma
    public int Cargador => weapon != null ? weapon.tamanoCargador : 0;

    public bool CargadorLleno => currAmmo >= Cargador;
    public bool CargadorVacio => currAmmo <= 0;

    // Balas que faltan para llenar el cargador
    public int BalasQueFaltan => Cargador - currAmmo;
}
