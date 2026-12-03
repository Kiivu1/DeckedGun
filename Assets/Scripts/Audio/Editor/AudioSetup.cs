using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

// Crea todo lo que necesita el sistema de audio: el AudioMixer con sus grupos y volúmenes expuestos,
// el AudioConfig en Resources y un SoundData (sin clips) por cada sonido del juego.
// Se puede ejecutar varias veces: solo crea lo que falta y nunca sobrescribe lo que ya existe.
public static class AudioSetup
{
    private const string MixerPath = "Assets/Audio/MainMixer.mixer";
    private const string SoundDataFolder = "Assets/Audio/SoundData";
    private const string ConfigPath = "Assets/Resources/AudioConfig.asset";

    private static readonly string[] MixerGroups = { "Music", "SFX", "UI" };

    [MenuItem("Tools/DeckedGun/Audio/Configurar audio")]
    public static void Run()
    {
        EnsureFolder("Assets/Audio");
        EnsureFolder("Assets/Audio/Music");
        EnsureFolder("Assets/Audio/SFX");
        EnsureFolder(SoundDataFolder);
        EnsureFolder("Assets/Resources");

        AudioMixer mixer = GetOrCreateMixer();

        AudioConfig config = AssetDatabase.LoadAssetAtPath<AudioConfig>(ConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<AudioConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
        }

        if (config.mixer == null) config.mixer = mixer;
        CreateMissingSounds(config.sounds);

        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"AudioSetup: listo. Arrastra los clips a los SoundData de {SoundDataFolder} y la música a {ConfigPath}");
        if (!Application.isBatchMode) Selection.activeObject = config;
    }

    // ---------- SoundData ----------

    static void CreateMissingSounds(GameSounds s)
    {
        // Armas
        Ensure(ref s.pistolShot, "SFX_PistolShot", AudioCategory.SFX, volume: 0.8f, pitch: 0.08f, maxSimultaneous: 6);
        Ensure(ref s.shotgunShot, "SFX_ShotgunShot", AudioCategory.SFX, maxSimultaneous: 3);
        Ensure(ref s.weaponSwitch, "SFX_WeaponSwitch", AudioCategory.SFX, volume: 0.6f, maxSimultaneous: 1);
        Ensure(ref s.cardDepleted, "SFX_CardDepleted", AudioCategory.SFX, volume: 0.8f, maxSimultaneous: 1);
        Ensure(ref s.reloadStart, "SFX_ReloadStart", AudioCategory.SFX, volume: 0.7f, maxSimultaneous: 1);
        Ensure(ref s.reloadShell, "SFX_ReloadShell", AudioCategory.SFX, volume: 0.7f, pitch: 0.08f, maxSimultaneous: 2);
        Ensure(ref s.reloadEnd, "SFX_ReloadEnd", AudioCategory.SFX, volume: 0.8f, maxSimultaneous: 1);

        // Enemigos (3D)
        Ensure(ref s.enemyHurt, "SFX_EnemyHurt", AudioCategory.SFX, volume: 0.7f, pitch: 0.1f, spatial: true, maxSimultaneous: 4, minInterval: 0.05f);
        Ensure(ref s.enemyDeath, "SFX_EnemyDeath", AudioCategory.SFX, pitch: 0.1f, spatial: true, maxSimultaneous: 4);
        Ensure(ref s.enemyAttack, "SFX_EnemyAttack", AudioCategory.SFX, volume: 0.8f, pitch: 0.1f, spatial: true, maxSimultaneous: 3);

        // Jugador
        Ensure(ref s.playerHurt, "SFX_PlayerHurt", AudioCategory.SFX, maxSimultaneous: 1);
        Ensure(ref s.playerDeath, "SFX_PlayerDeath", AudioCategory.SFX, pitch: 0f, maxSimultaneous: 1);
        Ensure(ref s.playerHeal, "SFX_PlayerHeal", AudioCategory.SFX, volume: 0.7f, maxSimultaneous: 1);
        Ensure(ref s.playerJump, "SFX_PlayerJump", AudioCategory.SFX, volume: 0.6f, maxSimultaneous: 1);
        Ensure(ref s.playerLand, "SFX_PlayerLand", AudioCategory.SFX, volume: 0.7f, maxSimultaneous: 1);
        Ensure(ref s.playerFootstep, "SFX_PlayerFootstep", AudioCategory.SFX, volume: 0.45f, pitch: 0.1f, maxSimultaneous: 2);

        // Oleadas
        Ensure(ref s.waveStart, "SFX_WaveStart", AudioCategory.SFX, pitch: 0f, maxSimultaneous: 1);
        Ensure(ref s.waveComplete, "SFX_WaveComplete", AudioCategory.SFX, pitch: 0f, maxSimultaneous: 1);

        // Tienda
        Ensure(ref s.shopOpen, "UI_ShopOpen", AudioCategory.UI, volume: 0.8f, maxSimultaneous: 1);
        Ensure(ref s.shopClose, "UI_ShopClose", AudioCategory.UI, volume: 0.8f, maxSimultaneous: 1);
        Ensure(ref s.purchaseSuccess, "UI_PurchaseSuccess", AudioCategory.UI, maxSimultaneous: 2);
        Ensure(ref s.purchaseFail, "UI_PurchaseFail", AudioCategory.UI, maxSimultaneous: 2);
        Ensure(ref s.coinsGained, "UI_CoinsGained", AudioCategory.UI, volume: 0.7f, maxSimultaneous: 3, minInterval: 0.05f);

        // Interfaz
        Ensure(ref s.buttonHover, "UI_ButtonHover", AudioCategory.UI, volume: 0.5f, maxSimultaneous: 1);
        Ensure(ref s.buttonClick, "UI_ButtonClick", AudioCategory.UI, volume: 0.8f, maxSimultaneous: 2);
    }

    // Si el campo está vacío, carga el asset con ese nombre o lo crea con estos valores.
    // pitch = variación de tono a cada lado de 1 (0.05 → entre 0.95 y 1.05)
    static void Ensure(ref SoundData field, string assetName, AudioCategory category, float volume = 1f,
        float pitch = 0.05f, bool spatial = false, int maxSimultaneous = 4, float minInterval = 0f)
    {
        if (field != null) return;

        string path = $"{SoundDataFolder}/{assetName}.asset";
        SoundData sound = AssetDatabase.LoadAssetAtPath<SoundData>(path);

        if (sound == null)
        {
            sound = ScriptableObject.CreateInstance<SoundData>();
            sound.clips = new AudioClip[0];
            sound.category = category;
            sound.volume = volume;
            sound.pitchRange = new Vector2(1f - pitch, 1f + pitch);
            sound.spatial = spatial;
            sound.maxSimultaneous = maxSimultaneous;
            sound.minInterval = minInterval;
            AssetDatabase.CreateAsset(sound, path);
        }

        field = sound;
    }

    // ---------- Mixer ----------

    // Unity no tiene una API pública para crear mixers por código, así que se usan las clases internas
    // del editor (las mismas que usa el menú Create > Audio Mixer). Si en otra versión de Unity fallara,
    // se avisa y el mixer se puede crear a mano (ver el mensaje de error).
    static AudioMixer CreateMixer()
    {
        try
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            Assembly editorAssembly = typeof(Editor).Assembly;
            Type controllerType = editorAssembly.GetType("UnityEditor.Audio.AudioMixerController", true);
            Type groupType = editorAssembly.GetType("UnityEditor.Audio.AudioMixerGroupController", true);
            Type groupPathType = editorAssembly.GetType("UnityEditor.Audio.AudioGroupParameterPath", true);

            object controller = controllerType.GetMethod("CreateMixerControllerAtPath", flags)
                .Invoke(null, new object[] { MixerPath });
            object master = controllerType.GetProperty("masterGroup", flags).GetValue(controller);

            MethodInfo createGroup = controllerType.GetMethod("CreateNewGroup", flags);
            MethodInfo addChild = controllerType.GetMethod("AddChildToParent", flags);
            PropertyInfo groupIdProperty = groupType.GetProperty("groupID", flags);

            List<GUID> groupIds = new List<GUID> { (GUID)groupIdProperty.GetValue(master) };
            ExposeVolume(controller, master, "MasterVolume", controllerType, groupType, groupPathType, flags);

            foreach (string groupName in MixerGroups)
            {
                object group = createGroup.Invoke(controller, new object[] { groupName, false });
                addChild.Invoke(controller, new[] { group, master });
                ExposeVolume(controller, group, groupName + "Volume", controllerType, groupType, groupPathType, flags);
                groupIds.Add((GUID)groupIdProperty.GetValue(group));
                EditorUtility.SetDirty((UnityEngine.Object)group);
            }

            CreateDefaultView(controller, groupIds, controllerType, flags);

            EditorUtility.SetDirty((UnityEngine.Object)controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(MixerPath);
            return AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        }
        catch (Exception e)
        {
            Debug.LogError("AudioSetup: no se pudo crear el mixer automáticamente. Créalo a mano en " + MixerPath +
                           " con los grupos Music, SFX y UI dentro de Master, expón el Volume de cada grupo " +
                           "(MasterVolume, MusicVolume, SFXVolume, UIVolume) y asígnalo en el AudioConfig.\n" + e);
            return null;
        }
    }

    // Un mixer creado por código no tiene ninguna "vista" de grupos (normalmente la crea la ventana del mixer),
    // y sin ella la ventana Audio Mixer no muestra los grupos. Se crea una vista con todos.
    // Solo afecta a cómo se ve el mixer en el editor: si falla, el audio funciona igual
    static void CreateDefaultView(object controller, List<GUID> groupIds, Type controllerType, BindingFlags flags)
    {
        try
        {
            PropertyInfo viewsProperty = controllerType.GetProperty("views", flags);
            Type viewType = viewsProperty.PropertyType.GetElementType();

            object view = Activator.CreateInstance(viewType);
            viewType.GetField("guids", flags).SetValue(view, groupIds.ToArray());
            viewType.GetField("name", flags).SetValue(view, "View");

            Array views = Array.CreateInstance(viewType, 1);
            views.SetValue(view, 0);
            viewsProperty.SetValue(controller, views);
            controllerType.GetProperty("currentViewIndex", flags)?.SetValue(controller, 0);
        }
        catch (Exception e)
        {
            Debug.LogWarning("AudioSetup: no se pudo crear la vista del mixer (solo afecta a cómo se ve en la ventana Audio Mixer). " + e.Message);
        }
    }

    // Usa el mixer que ya existe si está completo. Si le faltan volúmenes expuestos
    // (por ejemplo, porque una ejecución anterior falló a medias) lo borra y lo vuelve a crear
    static AudioMixer GetOrCreateMixer()
    {
        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer != null)
        {
            if (HasAllExposedParameters(mixer)) return mixer;

            Debug.LogWarning($"AudioSetup: el mixer {MixerPath} está incompleto (le faltan volúmenes expuestos). Se vuelve a crear.");
            AssetDatabase.DeleteAsset(MixerPath);
        }

        return CreateMixer();
    }

    static bool HasAllExposedParameters(AudioMixer mixer)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            HashSet<string> names = new HashSet<string>();

            Array parameters = (Array)mixer.GetType().GetProperty("exposedParameters", flags).GetValue(mixer);
            foreach (object parameter in parameters)
            {
                names.Add((string)parameter.GetType().GetField("name", flags).GetValue(parameter));
            }

            foreach (AudioCategory category in Enum.GetValues(typeof(AudioCategory)))
            {
                if (!names.Contains(GameAudioSettings.GetParameterName(category))) return false;
            }
            return true;
        }
        catch
        {
            return true; // Si no se puede comprobar, el mixer no se toca
        }
    }

    // Expone el volumen de un grupo como parámetro con el nombre indicado
    static void ExposeVolume(object controller, object group, string parameterName,
        Type controllerType, Type groupType, Type groupPathType, BindingFlags flags)
    {
        GUID volumeGuid = (GUID)groupType.GetMethod("GetGUIDForVolume", flags).Invoke(group, null);

        object path = Activator.CreateInstance(groupPathType, flags, null, new[] { group, volumeGuid }, null);
        controllerType.GetMethod("AddExposedParameter", flags).Invoke(controller, new[] { path });

        // Al exponerlo, Unity le pone un nombre genérico: se renombra
        PropertyInfo exposedProperty = controllerType.GetProperty("exposedParameters", flags);
        Array parameters = (Array)exposedProperty.GetValue(controller);
        Type parameterType = parameters.GetType().GetElementType();
        FieldInfo guidField = parameterType.GetField("guid", flags);
        FieldInfo nameField = parameterType.GetField("name", flags);

        for (int i = 0; i < parameters.Length; i++)
        {
            object parameter = parameters.GetValue(i);
            if ((GUID)guidField.GetValue(parameter) != volumeGuid) continue;

            nameField.SetValue(parameter, parameterName); // Es un struct: se modifica la copia y se vuelve a guardar
            parameters.SetValue(parameter, i);
        }

        exposedProperty.SetValue(controller, parameters);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
