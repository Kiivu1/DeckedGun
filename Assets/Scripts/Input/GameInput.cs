using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

// Controles del juego: todos los scripts leen el input desde aquí, nunca del teclado o del ratón directamente.
//
// Las teclas y los botones del mando NO están en el código: se configuran en Assets/InputSystem_Actions.inputactions
// (doble clic para abrirlo), que son las acciones de proyecto de Unity (Edit > Project Settings > Input System Package).
// Cambiar una tecla o añadir un botón del mando es editar ese asset.
//
// Mapas de acciones:
//  - Player: moverse, mirar, disparar, apuntar, saltar, correr, recargar, cambiar de arma e interactuar.
//  - System: Pause (Esc / Start), Skip (Intro / Start) y GodMode (F1 / Select). Siempre activo, aunque el jugador esté bloqueado.
//
// Para los avisos en pantalla, InteractKey y SkipKey dan el nombre de la tecla o del botón del último dispositivo usado.
//
// Uso:
//     Vector2 dir = GameInput.Move.ReadValue<Vector2>();
//     if (GameInput.Jump.WasPressedThisFrame()) ...
//     GameInput.Block(this);   // Al abrir un menú: el jugador deja de recibir controles
//     GameInput.Unblock(this); // Al cerrarlo
public static class GameInput
{
    // ---------- Mapa Player ----------
    public static InputAction Move => Get(ref move, "Player/Move");             // Vector2: WASD / stick izquierdo
    public static InputAction Look => Get(ref look, "Player/Look");             // Vector2: ratón / stick derecho
    public static InputAction Attack => Get(ref attack, "Player/Attack");       // Clic izquierdo / gatillo derecho
    public static InputAction Aim => Get(ref aim, "Player/Aim");                // Clic derecho / gatillo izquierdo
    public static InputAction Jump => Get(ref jump, "Player/Jump");             // Espacio / botón A
    public static InputAction Sprint => Get(ref sprint, "Player/Sprint");       // Shift izquierdo / pulsar el stick izquierdo
    public static InputAction Reload => Get(ref reload, "Player/Reload");       // R / botón X
    public static InputAction SelectWeapon => Get(ref selectWeapon, "Player/SelectWeapon"); // Teclas 1-9
    public static InputAction NextWeapon => Get(ref nextWeapon, "Player/Next");             // Rueda abajo / cruceta derecha
    public static InputAction PreviousWeapon => Get(ref previousWeapon, "Player/Previous"); // Rueda arriba / cruceta izquierda
    public static InputAction Interact => Get(ref interact, "Player/Interact"); // E / botón Y: puertas, tragaperras, salida...

    // ---------- Mapa System ----------
    public static InputAction Pause => Get(ref pause, "System/Pause");          // Esc / Start
    public static InputAction Skip => Get(ref skip, "System/Skip");             // Intro / Start: salta el vídeo de carga
    public static InputAction GodMode => Get(ref godMode, "System/GodMode");    // F1 / Select: activa o quita la invencibilidad

    private static InputAction move, look, attack, aim, jump, sprint, reload, selectWeapon, nextWeapon, previousWeapon, interact, pause, skip, godMode;

    // El último control usado es del mando: los avisos enseñan sus botones en vez de las teclas
    public static bool UsingGamepad { get; private set; }

    public static string InteractKey => KeyName(Interact, ref interactKey);
    public static string SkipKey => KeyName(Skip, ref skipKey);

    private static string interactKey, skipKey; // Se guardan para no crear el texto en cada frame

    // Quién está bloqueando al jugador ahora mismo (la tienda, el menú de ajustes...).
    // El jugador recupera los controles cuando ya no queda ninguno
    private static readonly HashSet<Object> blockers = new HashSet<Object>();

    public static bool PlayerBlocked => blockers.Count > 0;

    // Casilla de arma pulsada este frame (0 = tecla 1 ... 8 = tecla 9), o -1 si no se ha pulsado ninguna
    public static int WeaponSlotPressed()
    {
        if (!SelectWeapon.WasPressedThisFrame()) return -1;
        if (SelectWeapon.activeControl is KeyControl key)
        {
            int slot = key.keyCode - Key.Digit1;
            if (slot >= 0 && slot < 9) return slot;
        }
        return -1;
    }

    // Quita los controles del jugador (moverse, mirar, disparar...) mientras "owner" lo pida.
    // Pause sigue funcionando, para poder cerrar el menú con Esc
    public static void Block(Object owner)
    {
        if (owner != null && blockers.Add(owner)) ApplyBlock();
    }

    public static void Unblock(Object owner)
    {
        if (blockers.Remove(owner)) ApplyBlock();
    }

    static void ApplyBlock()
    {
        blockers.RemoveWhere(o => o == null); // Un menú destruido (por ejemplo, al recargar la escena) ya no bloquea

        InputActionAsset asset = InputSystem.actions;
        if (asset == null) return;

        // System (pausa, saltar vídeo, invencible) y UI siempre activos. En el editor Unity activa solas todas las
        // acciones del proyecto, pero en el build no: sin esto, en el build solo funcionaría el mapa Player
        foreach (InputActionMap map in asset.actionMaps)
        {
            if (map.name != "Player" && !map.enabled) map.Enable();
        }

        InputActionMap player = asset.FindActionMap("Player");
        if (player == null) return;

        if (blockers.Count > 0) player.Disable();
        else player.Enable();
    }

    // Nombre de la tecla o del botón de la acción, del teclado o del mando según lo último que se haya usado
    static string KeyName(InputAction action, ref string cache)
    {
        if (cache != null) return cache;
        string name = action.GetBindingDisplayString(InputBinding.MaskByGroup(UsingGamepad ? "Gamepad" : "Keyboard&Mouse"));
        cache = string.IsNullOrEmpty(name) ? "?" : name;
        return cache;
    }

    static void OnActionChange(object obj, InputActionChange change)
    {
        if (change != InputActionChange.ActionPerformed || !(obj is InputAction action) || action.activeControl == null) return;

        bool gamepad = action.activeControl.device is Gamepad;
        if (gamepad == UsingGamepad) return;
        UsingGamepad = gamepad;
        interactKey = skipKey = null;
    }

    static InputAction Get(ref InputAction cache, string path)
    {
        if (cache != null) return cache;

        InputActionAsset asset = InputSystem.actions;
        cache = asset != null ? asset.FindAction(path) : null;
        if (cache == null)
        {
            // Una acción vacía y desactivada: el juego no se rompe, solo no responde a ese control
            Debug.LogError($"GameInput: no existe la acción '{path}'. Revisa Assets/InputSystem_Actions.inputactions " +
                           "y que esté asignado en Project Settings > Input System Package.");
            cache = new InputAction(path);
        }
        return cache;
    }

    // Al empezar el juego (y en cada Play del editor): nadie bloquea y las acciones se vuelven a buscar
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        blockers.Clear();
        move = look = attack = aim = jump = sprint = reload = selectWeapon = nextWeapon = previousWeapon = interact = pause = skip = godMode = null;
        UsingGamepad = false;
        interactKey = skipKey = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        InputSystem.onActionChange -= OnActionChange;
        InputSystem.onActionChange += OnActionChange;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyBlock();
    }
}
