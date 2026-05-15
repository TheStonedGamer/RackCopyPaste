using System;
using System.Collections;
using System.Collections.Generic;
using MelonLoader;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

[assembly: MelonInfo(typeof(RackCopyPaste.Core), "RackCopyPaste", "1.0.0", "Brian")]
[assembly: MelonGame(null, "Data Center")]

namespace RackCopyPaste
{
    class ServerInfo
    {
        public int serverType;
        public int prefabID;
        public int sizeInU;
        public int positionIndex;
    }

    class SwitchInfo
    {
        public int switchType;
        public int prefabID;
        public int sizeInU;
        public int positionIndex;
    }

    class PatchPanelInfo
    {
        public int patchPanelType;
        public int prefabID;
        public int sizeInU;
        public int positionIndex;
    }

    class SFPInfo
    {
        public int switchPositionIndex; // positionIndex of the switch this SFP is in
        public int portIndex;           // index in cableLinkSwitchPorts
        public int sfpType;
        public int prefabID;
        public float speed;
    }

    class RackClipboard
    {
        public int[] saveIntArray  = Array.Empty<int>();
        public int[] saveIntArray2 = Array.Empty<int>();
        public float[] saveValue   = Array.Empty<float>();
        public bool arePositionsTurnedOff;
        public List<ServerInfo>     servers    = new List<ServerInfo>();
        public List<SwitchInfo>     switches   = new List<SwitchInfo>();
        public List<PatchPanelInfo> patchPanels = new List<PatchPanelInfo>();
        public List<SFPInfo>        sfpModules  = new List<SFPInfo>();
    }

    public class Core : MelonMod
    {
        static RackClipboard _clipboard;
        static string _status = "";
        static float _statusUntil;
        static GUIStyle _labelStyle;

        public override void OnInitializeMelon()
        {
            HarmonyInstance.PatchAll(System.Reflection.Assembly.GetExecutingAssembly());
            MelonLogger.Msg("[RackCopy] Harmony patches applied.");
        }

        public override void OnUpdate()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb[Key.End].wasPressedThisFrame)    TryCopyRack();
            if (kb[Key.Insert].wasPressedThisFrame) TryPasteRack();
            if (kb[Key.Delete].wasPressedThisFrame) TryDeleteRack();
            if (kb[Key.Home].wasPressedThisFrame)   TryClearRack();
        }

        public override void OnGUI()
        {
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle();
                _labelStyle.fontSize = 15;
                _labelStyle.alignment = TextAnchor.UpperRight;
                var st = new GUIStyleState();
                st.textColor = Color.white;
                _labelStyle.normal = st;
            }

            bool hasStatus = Time.time < _statusUntil && _status.Length > 0;
            bool hasClip   = _clipboard != null;
            if (!hasStatus && !hasClip) return;

            float w = 600f;
            float x = Screen.width - w - 10f;

            if (hasStatus)
                GUI.Label(new Rect(x, 10, w, 26), _status, _labelStyle);

            if (hasClip)
                GUI.Label(new Rect(x, 38, w, 26),
                    "[RackCopy] Clipboard: " + _clipboard.servers.Count + " server(s), " +
                    _clipboard.switches.Count + " switch(es), " +
                    _clipboard.patchPanels.Count + " patch panel(s), " +
                    _clipboard.sfpModules.Count + " SFP(s)  —  End copy  Ins paste  Del delete rack  Home clear rack",
                    _labelStyle);
        }

        static void Status(string msg, float secs = 4f)
        {
            _status = msg;
            _statusUntil = Time.time + secs;
            MelonLogger.Msg(msg);
        }

        // ── Targeting ────────────────────────────────────────────────────────

        static Rack LookedAtRack()
        {
            var cam = MainGameManager.instance != null ? MainGameManager.instance.playerCamera : null;
            if (cam == null) return null;
            RaycastHit hit;
            if (Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, 10f))
                return hit.transform.GetComponentInParent<Rack>();
            return null;
        }

        static RackMount LookedAtMount()
        {
            var cam = MainGameManager.instance != null ? MainGameManager.instance.playerCamera : null;
            if (cam == null) return null;
            RaycastHit hit;
            if (Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, 10f))
                return hit.transform.GetComponentInParent<RackMount>();
            return null;
        }

        // ── Copy ─────────────────────────────────────────────────────────────

        static void TryCopyRack()
        {
            Rack rack = null;
            try { rack = LookedAtRack(); } catch { }

            if (rack == null)
            {
                Status("[RackCopy] No rack in view  (look directly at a rack and press O)");
                return;
            }

            var clip = new RackClipboard();

            var mount = rack.rackMount;
            if (mount != null)
            {
                clip.saveIntArray  = ToManaged(mount.saveIntArray);
                clip.saveIntArray2 = ToManaged(mount.saveIntArray2);
                clip.saveValue     = ToManaged(mount.saveValue);
            }
            clip.arePositionsTurnedOff = rack.arePositionTurnedOff;

            // Devices live under parentUsableObjects, not as children of rack slots.
            // Find them by checking each device's currentRackPosition.rack reference.
            foreach (var server in UnityEngine.Object.FindObjectsOfType<Server>(true))
            {
                try
                {
                    if (server == null) continue;
                    var rp = server.currentRackPosition;
                    if (rp == null || rp.rack == null) continue;
                    if (rp.rack.gameObject.GetInstanceID() != rack.gameObject.GetInstanceID()) continue;
                    clip.servers.Add(new ServerInfo
                    {
                        serverType    = server.serverType,
                        prefabID      = server.prefabID,
                        sizeInU       = server.sizeInU,
                        positionIndex = rp.positionIndex,
                    });
                }
                catch { }
            }

            foreach (var sw in UnityEngine.Object.FindObjectsOfType<NetworkSwitch>(true))
            {
                try
                {
                    if (sw == null) continue;
                    var rp = sw.currentRackPosition;
                    if (rp == null || rp.rack == null) continue;
                    if (rp.rack.gameObject.GetInstanceID() != rack.gameObject.GetInstanceID()) continue;
                    clip.switches.Add(new SwitchInfo
                    {
                        switchType    = sw.switchType,
                        prefabID      = sw.prefabID,
                        sizeInU       = sw.sizeInU,
                        positionIndex = rp.positionIndex,
                    });

                }
                catch { }
            }

            // Capture all SFP/QSFP modules whose parent switch is in this rack.
            // Done separately so we don't depend on isSFPPort flag or insertedSFP being set.
            foreach (var sfp in UnityEngine.Object.FindObjectsOfType<SFPModule>(true))
            {
                try
                {
                    if (sfp == null || sfp.link == null) continue;
                    var parentSw = sfp.link.parentSwitch;
                    if (parentSw == null) continue;
                    var swRp = parentSw.currentRackPosition;
                    if (swRp == null || swRp.rack == null) continue;
                    if (swRp.rack.gameObject.GetInstanceID() != rack.gameObject.GetInstanceID()) continue;

                    // Find port index by reference equality
                    var swPorts = parentSw.cableLinkSwitchPorts;
                    int portIdx = -1;
                    if (swPorts != null)
                        for (int pi = 0; pi < swPorts.Length; pi++)
                            if (swPorts[pi] != null && swPorts[pi].Pointer == sfp.link.Pointer) { portIdx = pi; break; }
                    if (portIdx < 0) continue;

                    clip.sfpModules.Add(new SFPInfo
                    {
                        switchPositionIndex = swRp.positionIndex,
                        portIndex           = portIdx,
                        sfpType             = sfp.sfpType,
                        prefabID            = sfp.prefabID,
                        speed               = sfp.speed,
                    });
                }
                catch { }
            }

            foreach (var pp in UnityEngine.Object.FindObjectsOfType<PatchPanel>(true))
            {
                try
                {
                    if (pp == null) continue;
                    var rp = pp.currentRackPosition;
                    if (rp == null || rp.rack == null) continue;
                    if (rp.rack.gameObject.GetInstanceID() != rack.gameObject.GetInstanceID()) continue;
                    clip.patchPanels.Add(new PatchPanelInfo
                    {
                        patchPanelType = pp.patchPanelType,
                        prefabID       = pp.prefabID,
                        sizeInU        = pp.sizeInU,
                        positionIndex  = rp.positionIndex,
                    });
                }
                catch { }
            }

            _clipboard = clip;
            Status("[RackCopy] Copied: " + clip.servers.Count + " server(s), " +
                   clip.switches.Count + " switch(es), " + clip.patchPanels.Count + " patch panel(s), " +
                   clip.sfpModules.Count + " SFP(s)");
        }

        // ── Delete ───────────────────────────────────────────────────────────

        static void TryDeleteRack()
        {
            Rack rack = null;
            try { rack = LookedAtRack(); } catch { }

            if (rack == null)
            {
                Status("[RackCopy] No rack in view to delete  (look at a rack and press Del)");
                return;
            }

            // Build a set of all position UIDs that belong to this rack.
            // Used as a fallback when currentRackPosition is null (e.g. pasted devices
            // that didn't get fully registered still have the right rackPositionUID).
            var rackUIDSet = new System.Collections.Generic.HashSet<int>();
            int rackID = rack.gameObject.GetInstanceID();
            var positions = rack.positions;
            if (positions != null)
                for (int i = 0; i < positions.Length; i++)
                    try { if (positions[i] != null) rackUIDSet.Add(positions[i].rackPosGlobalUID); } catch { }

            bool IsInThisRack(RackPosition rp, int posUID)
            {
                try { if (rp != null && rp.rack != null && rp.rack.gameObject.GetInstanceID() == rackID) return true; } catch { }
                return posUID != 0 && rackUIDSet.Contains(posUID);
            }

            int removed = 0;

            // SFPs are parented to parentUsableObjects, not the switch GO — destroy separately first
            foreach (var sfp in UnityEngine.Object.FindObjectsOfType<SFPModule>(true))
            {
                try
                {
                    if (sfp == null) continue;
                    bool hit = false;
                    if (sfp.link != null && sfp.link.parentSwitch != null)
                    {
                        var sw = sfp.link.parentSwitch;
                        hit = IsInThisRack(sw.currentRackPosition, sw.rackPositionUID);
                    }
                    if (!hit) continue;
                    UnityEngine.Object.Destroy(sfp.gameObject);
                }
                catch { }
            }

            foreach (var server in UnityEngine.Object.FindObjectsOfType<Server>(true))
            {
                try
                {
                    if (server == null) continue;
                    if (!IsInThisRack(server.currentRackPosition, server.rackPositionUID)) continue;
                    UnityEngine.Object.Destroy(server.gameObject);
                    removed++;
                }
                catch { }
            }

            foreach (var sw in UnityEngine.Object.FindObjectsOfType<NetworkSwitch>(true))
            {
                try
                {
                    if (sw == null) continue;
                    if (!IsInThisRack(sw.currentRackPosition, sw.rackPositionUID)) continue;
                    UnityEngine.Object.Destroy(sw.gameObject);
                    removed++;
                }
                catch { }
            }

            foreach (var pp in UnityEngine.Object.FindObjectsOfType<PatchPanel>(true))
            {
                try
                {
                    if (pp == null) continue;
                    if (!IsInThisRack(pp.currentRackPosition, pp.rackPositionUID)) continue;
                    UnityEngine.Object.Destroy(pp.gameObject);
                    removed++;
                }
                catch { }
            }

            // Destroy the rack and reset the mount so it appears empty again
            var mount = rack.rackMount;
            UnityEngine.Object.Destroy(rack.gameObject);
            if (mount != null)
                try { mount.isRackInstantiated = false; } catch { }

            Status("[RackCopy] Rack deleted — " + removed + " device(s) removed");
        }

        // ── Clear ────────────────────────────────────────────────────────────

        static void TryClearRack()
        {
            Rack rack = null;
            try { rack = LookedAtRack(); } catch { }

            if (rack == null)
            {
                Status("[RackCopy] No rack in view to clear  (look at a rack and press Home)");
                return;
            }

            var rackUIDSet = new System.Collections.Generic.HashSet<int>();
            int rackID = rack.gameObject.GetInstanceID();
            var positions = rack.positions;
            if (positions != null)
                for (int i = 0; i < positions.Length; i++)
                    try { if (positions[i] != null) rackUIDSet.Add(positions[i].rackPosGlobalUID); } catch { }

            bool IsInThisRack(RackPosition rp, int posUID)
            {
                try { if (rp != null && rp.rack != null && rp.rack.gameObject.GetInstanceID() == rackID) return true; } catch { }
                return posUID > 0 && rackUIDSet.Contains(posUID);
            }

            int removed = 0;

            foreach (var sfp in UnityEngine.Object.FindObjectsOfType<SFPModule>(true))
            {
                try
                {
                    if (sfp == null || sfp.link == null || sfp.link.parentSwitch == null) continue;
                    var sw = sfp.link.parentSwitch;
                    if (!IsInThisRack(sw.currentRackPosition, sw.rackPositionUID)) continue;
                    UnityEngine.Object.Destroy(sfp.gameObject);
                }
                catch { }
            }

            foreach (var server in UnityEngine.Object.FindObjectsOfType<Server>(true))
            {
                try
                {
                    if (server == null) continue;
                    if (!IsInThisRack(server.currentRackPosition, server.rackPositionUID)) continue;
                    UnityEngine.Object.Destroy(server.gameObject);
                    removed++;
                }
                catch { }
            }

            foreach (var sw in UnityEngine.Object.FindObjectsOfType<NetworkSwitch>(true))
            {
                try
                {
                    if (sw == null) continue;
                    if (!IsInThisRack(sw.currentRackPosition, sw.rackPositionUID)) continue;
                    UnityEngine.Object.Destroy(sw.gameObject);
                    removed++;
                }
                catch { }
            }

            foreach (var pp in UnityEngine.Object.FindObjectsOfType<PatchPanel>(true))
            {
                try
                {
                    if (pp == null) continue;
                    if (!IsInThisRack(pp.currentRackPosition, pp.rackPositionUID)) continue;
                    UnityEngine.Object.Destroy(pp.gameObject);
                    removed++;
                }
                catch { }
            }

            // Reset all rack positions to unused
            if (positions != null)
                for (int i = 0; i < positions.Length; i++)
                    try { if (positions[i] != null) { positions[i].SetUsed(false); } } catch { }
            rack.arePositionTurnedOff = false;

            Status("[RackCopy] Rack cleared — " + removed + " device(s) removed");
        }

        // ── Paste ─────────────────────────────────────────────────────────────

        static void TryPasteRack()
        {
            if (_clipboard == null)
            {
                Status("[RackCopy] Nothing in clipboard  (look at a rack and press O first)");
                return;
            }

            Rack      targetRack  = null;
            RackMount targetMount = null;
            try { targetRack  = LookedAtRack();  } catch { }
            try { targetMount = LookedAtMount(); } catch { }

            if (targetRack == null && targetMount == null)
            {
                Status("[RackCopy] No rack or rack mount in view");
                return;
            }

            if (targetRack != null && targetMount == null)
                targetMount = targetRack.rackMount;

            // If the mount has no rack yet, install one first then fill devices
            if (targetMount != null && !targetMount.isRackInstantiated)
            {
                int rackType = _clipboard.saveIntArray.Length > 0 ? _clipboard.saveIntArray[0] : 0;
                Status("[RackCopy] Installing rack, please wait...", 6f);
                MelonCoroutines.Start(InstallThenFill(targetMount, rackType));
                return;
            }

            if (targetRack == null)
            {
                Status("[RackCopy] Target mount has no rack installed yet — stand in front of the empty mount to auto-install");
                return;
            }

            FillRack(targetRack);
        }

        static IEnumerator InstallThenFill(RackMount mount, int rackType)
        {
            // First try: CheatInsertRack with an instantiated rack prefab (synchronous, no purchase needed)
            if (!mount.isRackInstantiated)
            {
                try
                {
                    var rackPrefab = MainGameManager.instance.rackPrefab;
                    if (rackPrefab != null)
                    {
                        var rackGo = UnityEngine.Object.Instantiate(rackPrefab);
                        mount.CheatInsertRack(rackGo, rackType);
                    }
                }
                catch (Exception e) { MelonLogger.Warning("[RackCopy] CheatInsertRack: " + e.Message); }

                // Give it a couple of frames to settle
                yield return null;
                yield return null;
            }

            // Fallback: game's own install coroutine (needs a purchase normally, but cheat=true skips it)
            if (!mount.isRackInstantiated)
            {
                mount.StartCoroutine(mount.InstallRack(true, rackType));
                float deadline = Time.time + 8f;
                while (!mount.isRackInstantiated && Time.time < deadline)
                    yield return null;
            }

            if (!mount.isRackInstantiated)
            {
                Status("[RackCopy] Rack install failed — could not place rack on mount");
                yield break;
            }

            var rack = mount.GetComponentInChildren<Rack>(true);
            if (rack == null)
            {
                Status("[RackCopy] Could not find Rack component after install");
                yield break;
            }

            FillRack(rack);
        }

        static void FillRack(Rack targetRack)
        {
            var clip      = _clipboard;
            var positions = targetRack.positions;
            var mgr       = MainGameManager.instance;
            var saveData  = SaveData.instance;

            targetRack.arePositionTurnedOff = clip.arePositionsTurnedOff;

            int ok = 0, fail = 0;

            foreach (var si in clip.servers)
            {
                var rp = FindPosition(positions, si.positionIndex);
                if (rp == null || !targetRack.IsPositionAvailable(si.positionIndex, si.sizeInU))
                { fail++; continue; }

                GameObject go = null;
                try
                {
                    var prefab = mgr.GetServerPrefab(si.prefabID);
                    if (prefab == null) { fail++; continue; }

                    EnsureRackPositionUID(rp);

                    // Instantiate under the RackPosition transform — Start() will reparent to parentUsableObjects
                    go = UnityEngine.Object.Instantiate(prefab);
                    go.transform.SetParent(rp.transform);
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.identity;

                    var rb = go.GetComponent<Rigidbody>();
                    if (rb != null) { rb.isKinematic = true; rb.useGravity = false; rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }

                    var server = go.GetComponent<Server>() ?? go.GetComponentInChildren<Server>(true);
                    if (server == null) { UnityEngine.Object.Destroy(go); fail++; continue; }

                    server.ServerID         = server.GenerateUniqueServerId();
                    server.serverType       = si.serverType;
                    server.prefabID         = si.prefabID;
                    server.sizeInU          = si.sizeInU;
                    server.objectInHands    = false;
                    server.isDropAllowed    = true;
                    server.isOnTrolley      = false;
                    server.keepUpright      = false;
                    server.storedPosition   = si.positionIndex;
                    server.currentRackPosition = rp;
                    server.rackPositionUID  = rp.rackPosGlobalUID;
                    if (server.activeLinks != null) server.activeLinks.Clear();

                    // Increment Interact.uid counter (matches how RackBuilder does it)
                    if (saveData != null)
                    {
                        saveData.lastUsedRackPositionGlobalUID++;
                        ((Interact)(object)server).uid = saveData.lastUsedRackPositionGlobalUID;
                    }

                    int ttb = server.timeToBrake > 0 ? server.timeToBrake : 99999;
                    int eol = server.eolTime    > 0 ? server.eolTime    : 99999;
                    server.timeToBrake = ttb; server.eolTime = eol;
                    server.isBroken = false; server.isWarningCleared = true;

                    // Call Start() first so the MonoBehaviour fully initialises
                    try { server.Start(); } catch { }

                    var ssd = new ServerSaveData();
                    ssd.serverID        = server.ServerID;
                    ssd.serverType      = si.serverType;
                    ssd.prefabID        = si.prefabID;
                    ssd.rackPositionUID = rp.rackPosGlobalUID;
                    ssd.position        = go.transform.position;
                    ssd.rotation        = go.transform.rotation;
                    ssd.customerID      = 0;
                    ssd.ip              = "";
                    ssd.isOn            = false;
                    ssd.isBroken        = false;
                    ssd.isWarningCleared = true;
                    ssd.timeToBrake     = ttb;
                    ssd.eolTime         = eol;
                    server.ServerInsertedInRack(ssd);
                    server.isOn = false;

                    targetRack.MarkPositionAsUsed(si.positionIndex, si.sizeInU);
                    rp.SetUsed(true);
                    try { NetworkMap.instance.RegisterServer(server); } catch { }
                    ok++;
                }
                catch (Exception e) { MelonLogger.Warning("[RackCopy] Server: " + e.Message); if (go != null) UnityEngine.Object.Destroy(go); fail++; }
            }

            foreach (var swi in clip.switches)
            {
                var rp = FindPosition(positions, swi.positionIndex);
                if (rp == null || !targetRack.IsPositionAvailable(swi.positionIndex, swi.sizeInU))
                { fail++; continue; }

                GameObject go = null;
                try
                {
                    var prefab = mgr.GetSwitchPrefab(swi.switchType);
                    if (prefab == null) { fail++; continue; }

                    EnsureRackPositionUID(rp);

                    go = UnityEngine.Object.Instantiate(prefab);
                    go.transform.SetParent(rp.transform);
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.identity;

                    var rb = go.GetComponent<Rigidbody>();
                    if (rb != null) { rb.isKinematic = true; rb.useGravity = false; rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }

                    var sw = go.GetComponent<NetworkSwitch>() ?? go.GetComponentInChildren<NetworkSwitch>(true);
                    if (sw == null) { UnityEngine.Object.Destroy(go); fail++; continue; }

                    sw.switchId            = sw.GenerateUniqueSwitchId();
                    sw.switchType          = swi.switchType;
                    sw.prefabID            = swi.prefabID;
                    sw.sizeInU             = swi.sizeInU;
                    sw.objectInHands       = false;
                    sw.isDropAllowed       = true;
                    sw.isOnTrolley         = false;
                    sw.keepUpright         = false;
                    sw.storedPosition      = swi.positionIndex;
                    sw.currentRackPosition = rp;
                    sw.rackPositionUID     = rp.rackPosGlobalUID;
                    // temporarilyDisconnectedCables is initialised by SwitchInsertedInRack
                    if (sw.cableLinkSwitchPorts != null)
                        foreach (var cl in sw.cableLinkSwitchPorts)
                            if (cl != null) { cl.cableIDsOnLink = -1; cl.switchID = sw.switchId; cl.parentSwitch = sw; }

                    if (saveData != null)
                    {
                        saveData.lastUsedRackPositionGlobalUID++;
                        ((Interact)(object)sw).uid = saveData.lastUsedRackPositionGlobalUID;
                    }

                    int ttb = sw.timeToBrake > 0 ? sw.timeToBrake : 99999;
                    int eol = sw.eolTime    > 0 ? sw.eolTime    : 99999;
                    sw.timeToBrake = ttb; sw.eolTime = eol;
                    sw.isBroken = false; sw.isWarningCleared = true;

                    var swsd = new SwitchSaveData();
                    swsd.switchID        = sw.switchId;
                    swsd.switchType      = swi.switchType;
                    swsd.rackPositionUID = rp.rackPosGlobalUID;
                    swsd.position        = go.transform.position;
                    swsd.rotation        = go.transform.rotation;
                    swsd.isOn            = false;
                    swsd.label           = "";
                    swsd.isBroken        = false;
                    swsd.isWarningCleared = true;
                    swsd.timeToBrake     = ttb;
                    swsd.eolTime         = eol;
                    sw.SwitchInsertedInRack(swsd);
                    sw.isOn = false;

                    // Zero out SFP port speeds on empty ports
                    if (sw.cableLinkSwitchPorts != null)
                        foreach (var cl in sw.cableLinkSwitchPorts)
                            if (cl != null && cl.isSFPPort && cl.insertedSFP == null)
                                cl.connectionSpeed = 0f;

                    targetRack.MarkPositionAsUsed(swi.positionIndex, swi.sizeInU);
                    rp.SetUsed(true);
                    try { NetworkMap.instance.RegisterSwitch(sw); } catch { }

                    // Insert SFP modules
                    var swPorts = sw.cableLinkSwitchPorts;
                    foreach (var sfpInfo in clip.sfpModules)
                    {
                        if (sfpInfo.switchPositionIndex != swi.positionIndex) continue;
                        try
                        {
                            if (swPorts == null || sfpInfo.portIndex >= swPorts.Length) { fail++; continue; }
                            var link = swPorts[sfpInfo.portIndex];
                            if (link == null) { fail++; continue; }
                            var sfpPrefab = mgr.GetSfpPrefab(sfpInfo.prefabID);
                            if (sfpPrefab == null) { fail++; continue; }
                            var sfpGo = UnityEngine.Object.Instantiate(sfpPrefab);
                            sfpGo.transform.SetParent(rp.transform);
                            var sfpModule = sfpGo.GetComponent<SFPModule>() ?? sfpGo.GetComponentInChildren<SFPModule>(true);
                            if (sfpModule == null) { UnityEngine.Object.Destroy(sfpGo); fail++; continue; }
                            sfpModule.InsertDirectlyIntoPort(link);
                            ok++;
                        }
                        catch (Exception e) { MelonLogger.Warning("[RackCopy] SFP: " + e.Message); fail++; }
                    }

                    ok++;
                }
                catch (Exception e) { MelonLogger.Warning("[RackCopy] Switch: " + e.Message); if (go != null) UnityEngine.Object.Destroy(go); fail++; }
            }

            foreach (var ppi in clip.patchPanels)
            {
                var rp = FindPosition(positions, ppi.positionIndex);
                if (rp == null || !targetRack.IsPositionAvailable(ppi.positionIndex, ppi.sizeInU))
                { fail++; continue; }

                GameObject go = null;
                try
                {
                    var prefab = mgr.GetPatchPanelPrefab(ppi.patchPanelType);
                    if (prefab == null) { fail++; continue; }

                    EnsureRackPositionUID(rp);

                    go = UnityEngine.Object.Instantiate(prefab);
                    go.transform.SetParent(rp.transform);
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.identity;

                    var rb = go.GetComponent<Rigidbody>();
                    if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

                    var pp = go.GetComponent<PatchPanel>() ?? go.GetComponentInChildren<PatchPanel>(true);
                    if (pp == null) { UnityEngine.Object.Destroy(go); fail++; continue; }

                    pp.patchPanelId        = pp.GenerateUniquePatchPanelId();
                    pp.patchPanelType      = ppi.patchPanelType;
                    pp.prefabID            = ppi.prefabID;
                    pp.sizeInU             = ppi.sizeInU;
                    pp.objectInHands       = false;
                    pp.isDropAllowed       = true;
                    pp.isOnTrolley         = false;
                    pp.currentRackPosition = rp;
                    pp.rackPositionUID     = rp.rackPosGlobalUID;
                    pp.storedPosition      = ppi.positionIndex;

                    if (saveData != null)
                    {
                        saveData.lastUsedRackPositionGlobalUID++;
                        ((Interact)(object)pp).uid = saveData.lastUsedRackPositionGlobalUID;
                    }

                    var ppsd = new PatchPanelSaveData();
                    ppsd.patchPanelID    = pp.patchPanelId;
                    ppsd.patchPanelType  = ppi.patchPanelType;
                    ppsd.rackPositionUID = rp.rackPosGlobalUID;
                    ppsd.position        = go.transform.position;
                    ppsd.rotation        = go.transform.rotation;
                    pp.InsertedInRack(ppsd);

                    targetRack.MarkPositionAsUsed(ppi.positionIndex, ppi.sizeInU);
                    rp.SetUsed(true);
                    ok++;
                }
                catch (Exception e) { MelonLogger.Warning("[RackCopy] PatchPanel: " + e.Message); if (go != null) UnityEngine.Object.Destroy(go); fail++; }
            }

            string msg = "[RackCopy] Paste complete: " + ok + " device(s) placed";
            if (fail > 0) msg += ", " + fail + " skipped (slot occupied or unavailable)";
            Status(msg);
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        // Freshly-installed racks have positions with rackPosGlobalUID == -1 (or 0).
        // XxxInsertedInRack looks up by UID, so anything <= 0 fails the link.
        // Assign a real positive UID so the lookup succeeds.
        static void EnsureRackPositionUID(RackPosition rp)
        {
            if (rp.rackPosGlobalUID > 0) return;
            var mgr = MainGameManager.instance;
            var uid = mgr.lastUsedRackPositionGlobalUID + 1;
            mgr.lastUsedRackPositionGlobalUID = uid;
            if (SaveData.instance != null)
                SaveData.instance.lastUsedRackPositionGlobalUID = uid;
            rp.SetUID(uid);
        }

        static RackPosition FindPosition(Il2CppReferenceArray<RackPosition> positions, int positionIndex)
        {
            if (positions == null) return null;
            for (int i = 0; i < positions.Length; i++)
            {
                var rp = positions[i];
                if (rp != null && rp.positionIndex == positionIndex)
                    return rp;
            }
            if (positionIndex >= 0 && positionIndex < positions.Length)
                return positions[positionIndex];
            return null;
        }

        static int[] ToManaged(Il2CppStructArray<int> arr)
        {
            if (arr == null || arr.Length == 0) return Array.Empty<int>();
            var r = new int[arr.Length];
            for (int i = 0; i < arr.Length; i++) r[i] = arr[i];
            return r;
        }

        static float[] ToManaged(Il2CppStructArray<float> arr)
        {
            if (arr == null || arr.Length == 0) return Array.Empty<float>();
            var r = new float[arr.Length];
            for (int i = 0; i < arr.Length; i++) r[i] = arr[i];
            return r;
        }
    }

    [HarmonyPatch(typeof(Server), nameof(Server.ValidateRackPosition))]
    static class PatchServerValidate
    {
        static bool Prefix(ref bool __result) { __result = true; return false; }
    }

    [HarmonyPatch(typeof(NetworkSwitch), nameof(NetworkSwitch.ValidateRackPosition))]
    static class PatchSwitchValidate
    {
        static bool Prefix(ref bool __result) { __result = true; return false; }
    }

    [HarmonyPatch(typeof(PatchPanel), nameof(PatchPanel.ValidateRackPosition))]
    static class PatchPanelValidate
    {
        static bool Prefix(ref bool __result) { __result = true; return false; }
    }

    // InteractOnHover dynamically sets toolTipLocalisationID = 76 ("Device needs to be
    // in rack") every frame when it decides the device isn't properly racked — completely
    // independent of ValidateRackPosition. We postfix-patch all three device types:
    // if the device has a valid currentRackPosition but the tooltip just got set to 76,
    // clear it to 0 so the normal interaction prompt shows instead.
    // localisationID 76 = "Device needs to be in rack" (resources.assets string table)

    [HarmonyPatch(typeof(Server), "InteractOnHover")]
    static class PatchServerInteractHover
    {
        static void Postfix(Server __instance)
        {
            try
            {
                if (__instance.currentRackPosition != null && __instance.onHoverTextUID == 76)
                    __instance.onHoverTextUID = 62; // 62 = "Interact"
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(NetworkSwitch), "InteractOnHover")]
    static class PatchSwitchInteractHover
    {
        static void Postfix(NetworkSwitch __instance)
        {
            try
            {
                if (__instance.currentRackPosition != null)
                {
                    if (__instance.onHoverTextUID == 76)        __instance.onHoverTextUID = 62;
                    if (__instance.toolTipLocalisationID == 76) __instance.toolTipLocalisationID = 0;
                }
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(PatchPanel), "InteractOnHover")]
    static class PatchPanelInteractHover
    {
        static void Postfix(PatchPanel __instance)
        {
            try
            {
                if (__instance.currentRackPosition != null && __instance.onHoverTextUID == 76)
                    __instance.onHoverTextUID = 62;
            }
            catch { }
        }
    }
}
