using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MediaCheck {
    internal sealed class InstanceControl : IDisposable {
        internal static string TestSuffix = "";
        static string Name { get { return "MediaCheck.Control." + WindowsIdentity.GetCurrent().User.Value + "." + Process.GetCurrentProcess().SessionId + TestSuffix; } }
        readonly Control dispatcher;
        readonly Func<bool> allowed;
        readonly Action restart;
        readonly Thread server;
        readonly object gate = new object();
        NamedPipeServerStream active;
        bool stopped;
        internal InstanceControl(Control control, Func<bool> canRestart, Action action) {
            dispatcher = control; allowed = canRestart; restart = action;
            server = new Thread(Listen) { IsBackground = true, Name = "MediaCheck.Control" }; server.Start();
        }
        static string ReadMessage(Stream stream) {
            var buffer = new byte[64];
            var read = stream.ReadAsync(buffer, 0, buffer.Length);
            if (!read.Wait(2000)) throw new TimeoutException();
            return Encoding.ASCII.GetString(buffer, 0, read.Result).Trim();
        }
        void Listen() {
            while (true) {
                try {
                    var security = new PipeSecurity(); security.SetAccessRuleProtection(true, false);
                    security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
                    using (var pipe = new NamedPipeServerStream(Name, PipeDirection.InOut, 1, PipeTransmissionMode.Message, PipeOptions.Asynchronous, 1024, 1024, security)) {
                        lock (gate) { if (stopped) return; active = pipe; }
                        pipe.WaitForConnection();
                        string command = ReadMessage(pipe);
                        bool can = command == "restart" && !dispatcher.IsDisposed && (bool)dispatcher.Invoke(allowed);
                        byte[] reply = Encoding.ASCII.GetBytes(command == "ping" ? "ready" : can ? "ok" : "busy");
                        pipe.Write(reply, 0, reply.Length); pipe.Flush();
                        if (can && !dispatcher.IsDisposed) dispatcher.BeginInvoke(restart);
                    }
                } catch { lock (gate) { if (stopped) return; } Thread.Sleep(100); }
            }
        }
        internal static string Send(string command) {
            try {
                using (var pipe = new NamedPipeClientStream(".", Name, PipeDirection.InOut, PipeOptions.Asynchronous)) {
                    pipe.Connect(1200);
                    byte[] bytes = Encoding.ASCII.GetBytes(command); pipe.Write(bytes, 0, bytes.Length); pipe.Flush();
                    return ReadMessage(pipe);
                }
            } catch { return "unavailable"; }
        }
        public void Dispose() { lock (gate) { stopped = true; if (active != null) active.Dispose(); } }
    }
}
