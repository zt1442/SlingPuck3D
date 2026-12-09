using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Creates Assets/Audio/SlingPuckMixer.mixer (Master / Music / SFX / UI
/// groups + exposed MasterVolume parameter for mute) and verifies it loads.
/// Run from the command line (use run-editor.sh):
///   ./run-editor.sh -projectPath &lt;proj&gt; -batchmode -nographics -executeMethod MixerBuilder.CreateMixer -quit
/// Safe to re-run: if the mixer already exists and is complete it is left
/// alone; if it exists but is incomplete it is deleted and recreated (no
/// scene references to it exist yet — worker 2 wires the scene after this).
///
/// NOTE: Unity 6000.0.85f2 has no "Assets/Create/Audio Mixer" menu item in
/// batchmode, so creation goes through the internal AudioMixerController API
/// (UnityEditor.Audio.AudioMixerController.CreateMixerControllerAtPath) via
/// reflection. That type is internal, hence reflection throughout.
/// </summary>
public static class MixerBuilder
{
    const string MixerPath = "Assets/Audio/SlingPuckMixer.mixer";
    const string MasterVolumeParam = "MasterVolume";
    static readonly string[] GroupNames = { "Music", "SFX", "UI" };

    public static void CreateMixer()
    {
        AssetDatabase.Refresh();
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer != null && MixerIsComplete(mixer))
        {
            Debug.Log("MixerBuilder: mixer already complete at " + MixerPath + " — nothing to do.");
            return;
        }
        if (mixer != null)
        {
            Debug.LogWarning("MixerBuilder: existing mixer at " + MixerPath + " is incomplete — deleting and recreating it (no scene references exist yet).");
            AssetDatabase.DeleteAsset(MixerPath);
            AssetDatabase.Refresh();
        }

        object controller = CreateMixerController(MixerPath);
        if (controller == null)
        {
            Debug.LogError("MixerBuilder: could not create the mixer asset.");
            return;
        }
        AssetDatabase.Refresh();
        mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer == null)
        {
            Debug.LogError("MixerBuilder: mixer asset was not created at " + MixerPath + ".");
            return;
        }

        AddGroups(controller, mixer);
        ExposeMasterVolume(controller, mixer);
        EditorUtility.SetDirty(mixer);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        VerifyMixer();
        Debug.Log("MixerBuilder: done.");
    }

    /// <summary>Verify the mixer loads with all 4 groups + the mute parameter. Logs MIXER_OK or MIXER_FAIL.</summary>
    public static void VerifyMixer()
    {
        AssetDatabase.Refresh();
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer == null) { Debug.LogError("MIXER_FAIL: no mixer at " + MixerPath); return; }
        var found = new List<string>();
        foreach (var name in new[] { "Master", "Music", "SFX", "UI" })
        {
            var groups = mixer.FindMatchingGroups(name);
            if (groups != null && groups.Length > 0) found.Add(name);
            else Debug.LogError("MIXER_FAIL: group '" + name + "' not found (FindMatchingGroups).");
            var masterPath = mixer.FindMatchingGroups("Master/" + name);
            if (name != "Master" && (masterPath == null || masterPath.Length == 0))
                Debug.LogWarning("MIXER_WARN: group '" + name + "' is not under Master (path 'Master/" + name + "' not found).");
        }
        float vol;
        bool hasParam = mixer.GetFloat(MasterVolumeParam, out vol);
        Debug.Log("MIXER_OK: groups found [" + string.Join(",", found) + "], MasterVolume exposed=" + hasParam + " (value " + vol + ").");
        if (found.Count != 4 || !hasParam) Debug.LogError("MIXER_FAIL: incomplete mixer — see above.");
    }

    static bool MixerIsComplete(AudioMixer mixer)
    {
        foreach (var name in new[] { "Master", "Music", "SFX", "UI" })
        {
            var groups = mixer.FindMatchingGroups(name);
            if (groups == null || groups.Length == 0) return false;
        }
        float vol;
        return mixer.GetFloat(MasterVolumeParam, out vol);
    }

    // ------------------------------------------------------------------
    // Internal AudioMixerController API (reflection — the type is internal)
    // ------------------------------------------------------------------

    static Type ControllerType => typeof(EditorApplication).Assembly.GetType("UnityEditor.Audio.AudioMixerController");

    static object CreateMixerController(string path)
    {
        var type = ControllerType;
        if (type == null) { Debug.LogError("MixerBuilder: UnityEditor.Audio.AudioMixerController not found."); return null; }
        var method = type.GetMethod("CreateMixerControllerAtPath", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (method == null) { Debug.LogError("MixerBuilder: CreateMixerControllerAtPath not found."); return null; }
        try
        {
            var controller = method.Invoke(null, new object[] { path });
            Debug.Log("MixerBuilder: created mixer controller at " + path + ".");
            return controller;
        }
        catch (Exception e) { Debug.LogError("MixerBuilder: CreateMixerControllerAtPath failed — " + e); return null; }
    }

    static void AddGroups(object controller, AudioMixer mixer)
    {
        var type = controller.GetType();
        var createGroup = type.GetMethod("CreateNewGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var addChild = type.GetMethod("AddChildToParent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var masterProp = type.GetProperty("masterGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (createGroup == null || masterProp == null)
        {
            Debug.LogError("MixerBuilder: CreateNewGroup/masterGroup not found on the controller.");
            return;
        }
        object master = masterProp.GetValue(controller, null);
        foreach (var name in GroupNames)
        {
            var existing = mixer.FindMatchingGroups(name);
            if (existing != null && existing.Length > 0) { Debug.Log("MixerBuilder: group '" + name + "' already exists."); continue; }
            try
            {
                object group = createGroup.Invoke(controller, new object[] { name, false });
                if (group != null && addChild != null) addChild.Invoke(controller, new object[] { group, master });
                Debug.Log("MixerBuilder: created group '" + name + "' under Master.");
            }
            catch (Exception e) { Debug.LogError("MixerBuilder: creating group '" + name + "' failed — " + e); }
        }
    }

    static void ExposeMasterVolume(object controller, AudioMixer mixer)
    {
        float vol;
        if (mixer.GetFloat(MasterVolumeParam, out vol))
        {
            Debug.Log("MixerBuilder: '" + MasterVolumeParam + "' already exposed.");
            return;
        }
        var type = controller.GetType();
        var addParam = type.GetMethod("AddExposedParameter", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var masterProp = type.GetProperty("masterGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (addParam == null || masterProp == null)
        {
            Debug.LogError("MixerBuilder: AddExposedParameter/masterGroup not found on the controller.");
            return;
        }
        var paramType = addParam.GetParameters()[0].ParameterType;
        object path = BuildParameterPath(paramType, masterProp.GetValue(controller, null), "Volume");
        if (path == null) return;
        try
        {
            addParam.Invoke(controller, new object[] { path });
            Debug.Log("MixerBuilder: exposed Master volume parameter.");
        }
        catch (Exception e) { Debug.LogError("MixerBuilder: AddExposedParameter failed — " + e); return; }

        // The new parameter gets an auto-generated name — rename it to
        // "MasterVolume" (the name AudioManager.SetMuted uses).
        RenameNewestExposedParameter(controller, mixer);
    }

    /// <summary>Build an AudioParameterPath for (group, "Volume"). AudioParameterPath is abstract — the concrete subclass for group parameters is AudioGroupParameterPath(group, volumeGuid).</summary>
    static object BuildParameterPath(Type paramType, object groupController, string parameter)
    {
        var asm = typeof(EditorApplication).Assembly;
        Type concrete = asm.GetType("UnityEditor.Audio.AudioGroupParameterPath");
        if (concrete == null)
        {
            Debug.LogError("MixerBuilder: UnityEditor.Audio.AudioGroupParameterPath not found.");
            return null;
        }
        // The parameter is identified by its GUID — for volume, the group controller hands it out.
        var guidMethod = groupController.GetType().GetMethod("GetGUIDForVolume", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (guidMethod == null)
        {
            Debug.LogError("MixerBuilder: GetGUIDForVolume not found on the group controller.");
            return null;
        }
        object volumeGuid;
        try { volumeGuid = guidMethod.Invoke(groupController, null); }
        catch (Exception e) { Debug.LogError("MixerBuilder: GetGUIDForVolume failed — " + e); return null; }
        foreach (var ctor in concrete.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
        {
            var ps = ctor.GetParameters();
            if (ps.Length == 2 && ps[0].ParameterType.IsInstanceOfType(groupController) && ps[1].ParameterType.IsInstanceOfType(volumeGuid))
            {
                try { return ctor.Invoke(new object[] { groupController, volumeGuid }); }
                catch (Exception e) { Debug.LogError("MixerBuilder: AudioGroupParameterPath ctor failed — " + e); return null; }
            }
        }
        var ctors = new List<string>();
        foreach (var ctor in concrete.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            ctors.Add("(" + string.Join(",", Array.ConvertAll(ctor.GetParameters(), p => p.ParameterType.Name)) + ")");
        Debug.LogError("MixerBuilder: no (group, GUID) constructor on " + concrete.FullName + ". Ctors: " + string.Join(" ", ctors));
        return null;
    }

    static void RenameNewestExposedParameter(object controller, AudioMixer mixer)
    {
        var type = controller.GetType();
        var prop = type.GetProperty("exposedParameters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (prop == null) { Debug.LogError("MixerBuilder: exposedParameters property not found."); return; }
        var parameters = prop.GetValue(controller, null) as Array;
        if (parameters == null || parameters.Length == 0) { Debug.LogError("MixerBuilder: no exposed parameters after AddExposedParameter."); return; }
        // Log all exposed parameter names, then rename any that isn't already "MasterVolume".
        var names = new List<string>();
        object target = null;
        Type elemType = parameters.GetType().GetElementType();
        var nameField = elemType.GetField("name", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (var p in parameters)
        {
            string n = nameField != null ? (string)nameField.GetValue(p) : "?";
            names.Add(n);
            if (n != MasterVolumeParam) target = p;
        }
        Debug.Log("MixerBuilder: exposed parameters: [" + string.Join(",", names) + "].");
        if (target == null || nameField == null) return;
        if (elemType.IsValueType)
        {
            // Struct: copy the array, mutate the element, write the array back.
            var copy = (Array)parameters.Clone();
            for (int i = 0; i < copy.Length; i++)
            {
                object elem = copy.GetValue(i);
                if ((string)nameField.GetValue(elem) != MasterVolumeParam)
                {
                    nameField.SetValue(elem, MasterVolumeParam);
                    copy.SetValue(elem, i);
                }
            }
            prop.SetValue(controller, copy, null);
        }
        else
        {
            nameField.SetValue(target, MasterVolumeParam);
        }
        Debug.Log("MixerBuilder: renamed the exposed parameter to '" + MasterVolumeParam + "'.");
    }

    /// <summary>Diagnostic: probe how to add an exposed parameter — SerializedObject structure of m_ExposedParameters + AudioParameterPath subclasses/overloads.</summary>
    public static void ProbeExposedParameter()
    {
        // (a) Subclasses of AudioParameterPath + AddExposedParameter overloads.
        var asm = typeof(EditorApplication).Assembly;
        Type paramBase = asm.GetType("UnityEditor.Audio.AudioParameterPath");
        Debug.Log("MixerBuilder: AudioParameterPath isAbstract=" + (paramBase != null ? paramBase.IsAbstract.ToString() : "TYPE MISSING") + " isClass=" + (paramBase != null ? paramBase.IsClass.ToString() : "?"));
        foreach (var t in asm.GetTypes())
        {
            if (t == null || paramBase == null || t == paramBase) continue;
            if (paramBase.IsAssignableFrom(t)) Debug.Log("MixerBuilder: AudioParameterPath subclass: " + t.FullName);
        }
        var ctrlType = asm.GetType("UnityEditor.Audio.AudioMixerController");
        foreach (var m in ctrlType.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (m.Name != "AddExposedParameter") continue;
            Debug.Log("MixerBuilder: AddExposedParameter(" + string.Join(",", Array.ConvertAll(m.GetParameters(), p => p.ParameterType.FullName)) + ")");
        }

        // (b) SerializedObject structure of the mixer controller's m_ExposedParameters.
        var all = AssetDatabase.LoadAllAssetsAtPath(MixerPath);
        UnityEngine.Object controllerObj = null;
        foreach (var o in all) if (o != null && o.GetType().Name == "AudioMixerController") controllerObj = o;
        if (controllerObj == null) { Debug.LogError("MixerBuilder: no AudioMixerController sub-asset found in " + MixerPath); return; }
        var so = new SerializedObject(controllerObj);
        var exposed = so.FindProperty("m_ExposedParameters");
        if (exposed == null) { Debug.LogError("MixerBuilder: m_ExposedParameters not found on the controller."); return; }
        Debug.Log("MixerBuilder: m_ExposedParameters type=" + exposed.propertyType + " arraySize=" + exposed.arraySize);
        exposed.InsertArrayElementAtIndex(exposed.arraySize);
        var elem = exposed.GetArrayElementAtIndex(exposed.arraySize - 1);
        var it = elem.Copy();
        var end = it.GetEndProperty();
        while (it.NextVisible(true) && !SerializedProperty.EqualContents(it, end))
            Debug.Log("MixerBuilder: exposed-param element child: " + it.propertyPath + " type=" + it.propertyType);
        // Master group volume GUID, for the exposed parameter's guid field.
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        var masterGroup = mixer != null ? mixer.outputAudioMixerGroup : null;
        Debug.Log("MixerBuilder: master runtime group = " + (masterGroup != null ? masterGroup.name : "null"));
        foreach (var o in all)
        {
            if (o == null || o.GetType().Name != "AudioMixerGroupController") continue;
            var gso = new SerializedObject(o);
            var nameProp = gso.FindProperty("m_Name");
            if (nameProp != null && nameProp.stringValue == "Master")
            {
                var vol = gso.FindProperty("m_Volume");
                Debug.Log("MixerBuilder: Master m_Volume property type=" + (vol != null ? vol.propertyType.ToString() : "missing") + " value=" + (vol != null ? vol.stringValue : "?"));
            }
        }
        Debug.Log("MixerBuilder: probe done (no changes saved).");
    }

    // ------------------------------------------------------------------
    // Diagnostics (kept for future debugging)
    // ------------------------------------------------------------------

    /// <summary>Diagnostic: list every loaded type with "Mixer" in its name and its methods, to find the internal mixer-creation API.</summary>
    public static void DumpMixerTypes()
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = e.Types; }
            catch { continue; }
            foreach (var type in types)
            {
                if (type == null || type.Name.IndexOf("Mixer", StringComparison.OrdinalIgnoreCase) < 0) continue;
                Debug.Log("MixerBuilder: TYPE " + type.FullName + " (assembly " + asm.GetName().Name + ")");
                MethodInfo[] methods;
                try { methods = type.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly); }
                catch { continue; }
                foreach (var m in methods)
                {
                    if (m.Name.StartsWith("get_") || m.Name.StartsWith("set_") || m.Name.StartsWith("add_") || m.Name.StartsWith("remove_")) continue;
                    var ps = m.GetParameters();
                    string sig = string.Join(",", Array.ConvertAll(ps, p => p.ParameterType.Name));
                    Debug.Log("MixerBuilder:   " + (m.IsStatic ? "static " : "") + m.ReturnType.Name + " " + m.Name + "(" + sig + ")");
                }
            }
        }
        Debug.Log("MixerBuilder: type dump done.");
    }

    /// <summary>Diagnostic: dump fields/properties/constructors of the mixer controller types.</summary>
    public static void DumpMixerMembers()
    {
        foreach (var typeName in new[]
        {
            "UnityEditor.Audio.AudioMixerController",
            "UnityEditor.Audio.AudioMixerGroupController",
            "UnityEditor.AudioParameterPath",
            "UnityEditor.Audio.ExposedAudioParameter",
            "UnityEditor.ProjectWindowCallback.DoCreateAudioMixer",
        })
        {
            var type = Type.GetType(typeName + ", UnityEditor.CoreModule")
                ?? Type.GetType(typeName);
            if (type == null) { Debug.Log("MixerBuilder: TYPE NOT FOUND: " + typeName); continue; }
            Debug.Log("MixerBuilder: MEMBERS " + type.FullName + " (public=" + type.IsPublic + ", abstract=" + type.IsAbstract + ")");
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                Debug.Log("MixerBuilder:   field " + (f.IsStatic ? "static " : "") + f.FieldType.Name + " " + f.Name);
            foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                Debug.Log("MixerBuilder:   prop " + p.PropertyType.Name + " " + p.Name + (p.CanRead ? " get" : "") + (p.CanWrite ? " set" : ""));
            foreach (var c in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                Debug.Log("MixerBuilder:   ctor(" + string.Join(",", Array.ConvertAll(c.GetParameters(), x => x.ParameterType.Name)) + ")");
        }
        Debug.Log("MixerBuilder: member dump done.");
    }
}
