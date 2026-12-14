using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace DigiPhant
{
    // MediaPipe owns camera capture; Unity displays its local JPEG preview.
    public class DigiPhantCameraPreview : MonoBehaviour
    {
        public bool autoStartBridge = true;
        [Tooltip("Index among physical computer webcams. Zero prefers the built-in camera.")]
        [Range(0, 8)] public int cameraIndex;
        public bool showPreview = true;
        public string Status { get; private set; } = "Starting camera...";
        public bool HasLiveFrame => texture != null && Time.realtimeSinceStartup - lastFrame < 2;
        DigiPhantController controller;
        UdpClient receiver;
        Process ownedBridge;
        Texture2D texture;
        float lastFrame = -1000;
        float startAfter;
        float nextRead;
        bool startAttempted;
        // A sharp preview arrives as several datagrams: "DPV1", frame number, piece index, piece count, JPEG bytes.
        const int PieceHeader = 7;
        byte[][] pieces;
        int pieceFrame = -1, piecesHeld;
        string bridgeOutput = "";
        volatile string webcamName = "";
        readonly object outputLock = new object();

        void OnEnable()
        {
            if (!Application.isPlaying || Application.isBatchMode) return;
            BeginPreview();
        }
        public void BeginPreview()
        {
            StopPreview();
            controller = GetComponent<DigiPhantController>();
            if (controller == null) { Status = "Missing elephant controls"; return; }
            try
            {
                receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, controller.port + 2));
                receiver.Client.Blocking = false;
                // Room for a whole sharp frame between polls; the system default still works for small previews.
                try { receiver.Client.ReceiveBufferSize = 1 << 20; } catch (SocketException) { }
                nextRead = 0;
                // Allow an existing local bridge two preview frames to announce itself.
                startAfter = Time.realtimeSinceStartup + .2f;
                startAttempted = false;
                Status = "Connecting to camera...";
            }
            catch (Exception e) when (e is SocketException || e is ArgumentOutOfRangeException)
            { Status = "Preview could not start: " + e.Message; }
        }
        public bool AcceptJpeg(byte[] bytes, float now)
        {
            if (bytes == null || bytes.Length < 4 || bytes.Length > 400000 || bytes[0] != 0xff || bytes[1] != 0xd8) return false;
            if (texture == null) texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!ImageConversion.LoadImage(texture, bytes, false)) return false;
            lastFrame = now;
            Status = webcamName.Length == 0 ? "Live camera" : "Live camera · " + webcamName;
            return true;
        }
        /// <summary>Takes one preview datagram: a whole small JPEG, or one piece of a sharp one.</summary>
        public bool AcceptDatagram(byte[] bytes, float now)
        {
            if (bytes == null || bytes.Length <= PieceHeader || bytes[0] != 'D' || bytes[1] != 'P' || bytes[2] != 'V' || bytes[3] != '1')
                return AcceptJpeg(bytes, now);
            int frame = bytes[4], index = bytes[5], count = bytes[6];
            if (count == 0 || index >= count) return false;
            if (pieces == null || frame != pieceFrame || pieces.Length != count)
            {
                // A new frame began; whatever was missing from the last one is dropped with it.
                pieces = new byte[count][];
                pieceFrame = frame;
                piecesHeld = 0;
            }
            if (pieces[index] == null) piecesHeld++;
            pieces[index] = bytes;
            if (piecesHeld < count) return false;
            int total = 0;
            foreach (var piece in pieces) total += piece.Length - PieceHeader;
            var jpeg = new byte[total];
            int at = 0;
            foreach (var piece in pieces)
            {
                Buffer.BlockCopy(piece, PieceHeader, jpeg, at, piece.Length - PieceHeader);
                at += piece.Length - PieceHeader;
            }
            pieces = null;
            pieceFrame = -1;
            return AcceptJpeg(jpeg, now);
        }
        public void PollPreview(float now)
        {
            if (receiver == null) return;
            try
            {
                var sender = new IPEndPoint(IPAddress.Loopback, 0);
                for (int i = 0; i < 256 && receiver.Available > 0; i++) AcceptDatagram(receiver.Receive(ref sender), now);
            }
            catch (SocketException e) { Status = "Preview connection: " + e.Message; }
        }
        void Update()
        {
            if (receiver == null) return;
            float now = Time.realtimeSinceStartup;
            if (now >= nextRead) { PollPreview(now); nextRead = now + .04f; }
            if (!startAttempted && now >= startAfter)
            {
                startAttempted = true;
                if (autoStartBridge && !HasLiveFrame && !Application.isBatchMode) LaunchBridge();
            }
            if (ownedBridge != null && ownedBridge.HasExited)
            {
                string detail;
                lock (outputLock) detail = bridgeOutput;
                Status = "Camera stopped. Check camera permission or close an old tracking window, then Retry.";
                if (!string.IsNullOrWhiteSpace(detail)) UnityEngine.Debug.LogWarning("DigiPhant camera bridge: " + detail);
                ownedBridge.Dispose();
                ownedBridge = null;
            }
            else if (texture != null && !HasLiveFrame) Status = "Camera feed interrupted";
        }
        void LaunchBridge()
        {
#if UNITY_EDITOR
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../DigiPhantStarter/Tracking"));
            string executable = Path.Combine(folder, Application.platform == RuntimePlatform.WindowsEditor
                ? ".venv/Scripts/python.exe" : ".venv/bin/python");
            if (!File.Exists(executable) || !File.Exists(Path.Combine(folder, "pose_landmarker_full.task")))
            { Status = "Camera setup needed: follow DigiPhantStarter/AGENT_SETUP.md."; return; }
            string prefix="-u bridge.py ";
#else
            string folder=Path.Combine(Application.streamingAssetsPath,"DesktopCamera");
            string executable=Path.Combine(folder,Application.platform==RuntimePlatform.WindowsPlayer?"GestureCamera.exe":"GestureCamera");
            string prefix="";
            if(!File.Exists(executable)){Status="Desktop webcam helper missing from this game.";return;}
#endif
            try
            {
                webcamName = "";
                lock (outputLock) bridgeOutput = "";
                // WorkingDirectory makes all arguments fixed filenames or validated integers.
                var info = new ProcessStartInfo(executable,
                    prefix + "--watch-stdin --no-window --people " + controller.performerCount +
                    " --camera " + Mathf.Clamp(cameraIndex, 0, 8) + " --port " + controller.port)
                {
                    WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8
                };
                ownedBridge = new Process { StartInfo = info };
                ownedBridge.OutputDataReceived += CaptureOutput;
                ownedBridge.ErrorDataReceived += CaptureOutput;
                ownedBridge.Start();
                ownedBridge.BeginOutputReadLine();
                ownedBridge.BeginErrorReadLine();
                Status = "Opening webcam — allow camera access if prompted";
            }
            catch (Exception e)
            {
                ownedBridge?.Dispose(); ownedBridge = null;
                Status = "Camera launch failed: " + e.Message;
            }
        }
        void CaptureOutput(object sender, DataReceivedEventArgs args)
        {
            if (args.Data == null) return;
            const string prefix = "Computer webcam: ";
            if (args.Data.StartsWith(prefix, StringComparison.Ordinal)) webcamName = args.Data.Substring(prefix.Length);
            lock (outputLock)
            {
                bridgeOutput += args.Data + "\n";
                if (bridgeOutput.Length > 4000) bridgeOutput = bridgeOutput.Substring(bridgeOutput.Length - 4000);
            }
        }
        internal Process ReleaseBridge()
        {
            var bridge=ownedBridge;
            if(bridge==null)return null;
            bridge.OutputDataReceived-=CaptureOutput;
            bridge.ErrorDataReceived-=CaptureOutput;
            ownedBridge=null;
            if(!bridge.HasExited)return bridge;
            bridge.Dispose();
            return null;
        }
        internal void AdoptBridge(Process bridge)
        {
            ownedBridge=bridge;
            ownedBridge.OutputDataReceived+=CaptureOutput;
            ownedBridge.ErrorDataReceived+=CaptureOutput;
            startAttempted=true;
        }
        public void StopPreview()
        {
            receiver?.Close(); receiver = null;
            if (ownedBridge != null)
            {
                try { if (!ownedBridge.HasExited) ownedBridge.StandardInput.Close(); }
                catch (IOException) { }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                ownedBridge.Dispose(); ownedBridge = null;
            }
            if (texture != null)
            {
                if (Application.isPlaying) Destroy(texture);
                else DestroyImmediate(texture);
            }
            texture = null;
            lastFrame = -1000;
        }
        void OnDisable() => StopPreview();
        public void DrawInline(float width)
        {
            if (!showPreview) return;
            GUILayout.Label("CAMERA PREVIEW");
            // As tall as the picture's own shape allows, up to 60% of the screen, so a wide panel gets a big picture.
            float shape = texture != null && texture.width > 0 ? (float)texture.height / texture.width : 9f / 16f;
            float height = Mathf.Min(width * shape, Screen.height * .6f);
            Rect picture = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(picture, Texture2D.blackTexture, ScaleMode.StretchToFill, false);
            if (HasLiveFrame) GUI.DrawTexture(picture, texture, ScaleMode.ScaleToFit);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Status, new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 11 });
            if (GUILayout.Button("Retry", GUILayout.Width(54))) BeginPreview();
            GUILayout.EndHorizontal();
        }
    }
}
