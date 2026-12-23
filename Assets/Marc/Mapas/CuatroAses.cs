using System;
using UnityEngine;

// Los cuatro ases de El Gran Casino. Hay uno en cada sala de palo. Con los cuatro en la mano se colocan en la ruleta,
// y eso da la energía del mapa: la ruleta funciona y se abre la sala VIP.
// De la tecla, los avisos y el progreso guardado se encarga ZonasMapa.
public class CuatroAses : MonoBehaviour
{
    [Serializable]
    public class As
    {
        public string nombre;             // "as de picas"
        public Collider pedestal;
        public Transform carta;           // Flota y gira encima del pedestal hasta que se recoge
        public GameObject colocado;       // La carta que aparece en la ruleta (opcional)
        [NonSerialized] public bool recogido;
        [NonSerialized] public Vector3 reposo;
    }

    public As[] ases;
    public float gradosPorSegundo = 60f;
    public float altura = 0.12f;          // Lo que sube y baja la carta al flotar
    public SoundData sonidoRecoger;

    public bool Colocados { get; private set; }

    public int Recogidos
    {
        get
        {
            int n = 0;
            foreach (As a in ases) if (a.recogido) n++;
            return n;
        }
    }

    void Awake()
    {
        foreach (As a in ases) a.reposo = a.carta.localPosition;
        Actualizar();
    }

    public void Recoger(As a, bool alInstante = false)
    {
        a.recogido = true;
        if (!alInstante) AudioManager.PlayAt(sonidoRecoger, a.pedestal.transform.position);
        Actualizar();
    }

    public void Colocar()
    {
        Colocados = true;
        Actualizar();
    }

    void Actualizar()
    {
        foreach (As a in ases)
        {
            a.carta.gameObject.SetActive(!a.recogido);
            if (a.colocado != null) a.colocado.SetActive(Colocados);
        }
    }

    void Update()
    {
        foreach (As a in ases)
        {
            if (a.recogido) continue;
            a.carta.Rotate(0f, gradosPorSegundo * Time.deltaTime, 0f, Space.World);
            a.carta.localPosition = a.reposo + Vector3.up * (Mathf.Sin(Time.time * 2f) * altura);
        }
    }
}
