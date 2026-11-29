using UnityEngine;

namespace UITK.Manager
{
    /// <summary>창의 원하는 위치 저장소. 키 = 창 ID + 방향.</summary>
    public interface IWindowPositionStore
    {
        bool TryLoad(string key, out WindowPlacement placement);
        void Save(string key, WindowPlacement placement);
        void Delete(string key);
    }

    public sealed class PlayerPrefsWindowPositionStore : IWindowPositionStore
    {
        const string Prefix = "UITK.WindowPlacement.";

        public bool TryLoad(string key, out WindowPlacement placement)
        {
            placement = default;
            string json = PlayerPrefs.GetString(Prefix + key, null);
            if (string.IsNullOrEmpty(json)) return false;
            try { placement = JsonUtility.FromJson<WindowPlacement>(json); }
            catch { return false; }
            return placement.valid;
        }

        public void Save(string key, WindowPlacement placement) => PlayerPrefs.SetString(Prefix + key, JsonUtility.ToJson(placement));

        public void Delete(string key) => PlayerPrefs.DeleteKey(Prefix + key);
    }
}
