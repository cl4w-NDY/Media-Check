using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MediaCheck {
    // Windows may silently remove a low-level hook if its owning UI thread is busy.
    internal sealed class MouseSelectionWatcher : IDisposable {
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint message, IntPtr w, IntPtr l);
        readonly Thread thread;
        readonly Control dispatcher;
        readonly Action selected;
        readonly Native.MouseProc callback;
        readonly ManualResetEvent ready = new ManualResetEvent(false);
        IntPtr hook;
        uint threadId;
        bool down;
        Native.Point origin;
        int lastClick;
        public bool Available { get { return hook != IntPtr.Zero; } }
        public MouseSelectionWatcher(Control target, Action selection) {
            dispatcher = target; selected = selection; callback = Mouse;
            thread = new Thread(Run) { IsBackground = true, Name = "MediaCheck.Mouse" };
            thread.SetApartmentState(ApartmentState.STA); thread.Start(); ready.WaitOne(2000);
        }
        void Run() {
            threadId = GetCurrentThreadId();
            using (var queueWindow = new Control()) {
                var handle = queueWindow.Handle;
                hook = Native.SetWindowsHookEx(14, callback, Native.GetModuleHandle(null), 0);
                ready.Set();
                try { Application.Run(); }
                finally { if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook); }
            }
        }
        IntPtr Mouse(int code, IntPtr message, IntPtr data) {
            if (code >= 0) {
                int msg = message.ToInt32();
                if (msg == 0x020A && Notification.RouteWheel((Native.MouseData)Marshal.PtrToStructure(data, typeof(Native.MouseData)))) return new IntPtr(1);
                if (msg == 0x0201) { origin = ((Native.MouseData)Marshal.PtrToStructure(data, typeof(Native.MouseData))).Point; down = true; }
                if (msg == 0x0202 && down) {
                    down = false;
                    var point = ((Native.MouseData)Marshal.PtrToStructure(data, typeof(Native.MouseData))).Point;
                    int now = Environment.TickCount;
                    bool selection = Math.Abs(point.X - origin.X) > 3 || Math.Abs(point.Y - origin.Y) > 3 || unchecked((uint)(now - lastClick)) < SystemInformation.DoubleClickTime;
                    lastClick = now;
                    if (selection && !dispatcher.IsDisposed) {
                        try { dispatcher.BeginInvoke(selected); } catch (InvalidOperationException) { }
                    }
                }
            }
            return Native.CallNextHookEx(hook, code, message, data);
        }
        public void Dispose() {
            if (threadId != 0) PostThreadMessage(threadId, 0x12, IntPtr.Zero, IntPtr.Zero);
            if (thread.Join(2000)) ready.Dispose();
        }
    }
}
