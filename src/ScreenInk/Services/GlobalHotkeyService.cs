using System;
using System.Collections.Generic;
using System.Windows.Interop;
using ScreenInk.Helpers;

namespace ScreenInk.Services
{
    public class GlobalHotkeyService : IDisposable
    {
        private HwndSource _source;
        private int _currentId = 9000;
        private Dictionary<int, Action> _hotkeyActions = new Dictionary<int, Action>();

        public GlobalHotkeyService()
        {
            var parameters = new HwndSourceParameters("GlobalHotkeyWindow")
            {
                WindowStyle = 0,
                ExtendedWindowStyle = 0,
                Width = 0,
                Height = 0
            };
            _source = new HwndSource(parameters);
            _source.AddHook(HwndHook);
        }

        public int RegisterKey(uint modifiers, uint key, Action onTriggered)
        {
            int id = _currentId++;
            if (Win32.RegisterHotKey(_source.Handle, id, modifiers, key))
            {
                _hotkeyActions[id] = onTriggered;
                return id;
            }
            return -1;
        }

        public void UnregisterKey(int id)
        {
            if (_hotkeyActions.ContainsKey(id))
            {
                Win32.UnregisterHotKey(_source.Handle, id);
                _hotkeyActions.Remove(id);
            }
        }

        public void UnregisterAll()
        {
            foreach (var id in _hotkeyActions.Keys)
            {
                Win32.UnregisterHotKey(_source.Handle, id);
            }
            _hotkeyActions.Clear();
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_HOTKEY = 0x0312;
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (_hotkeyActions.TryGetValue(id, out var action))
                {
                    action?.Invoke();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            UnregisterAll();
            _source?.RemoveHook(HwndHook);
            _source?.Dispose();
        }
    }
}
