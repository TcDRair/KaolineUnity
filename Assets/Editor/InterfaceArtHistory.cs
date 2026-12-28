using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Only the desired revision participates in Undo. The last written bytes must
// stay outside Undo, including when the History window jumps several groups.
internal sealed class InterfaceArtHistory : ScriptableObject
{
    [SerializeField] string revision;
    [NonSerialized] string path, written;
    [NonSerialized] Action imported;
    static InterfaceArtHistory current;
    internal static string Warning { get; private set; }
    static readonly UTF8Encoding Utf8 = new(false, true);

    internal static string Read(string file) => Utf8.GetString(File.ReadAllBytes(file));

    internal static void Apply(string file, string before, string after, string label)
    {
        if (before == after) return;
        if (current && (current.path != file || current.written != before)) current.Detach();
        if (!current)
        {
            current = CreateInstance<InterfaceArtHistory>();
            current.Initialize(file, before, () =>
            {
                AssetDatabase.ImportAsset(file, ImportAssetOptions.ForceSynchronousImport);
                StudioPreview.Queue();
            });
        }
        current.Commit(before, after, label);
        Warning = null;
    }

    void Initialize(string file, string original, Action refresh)
    {
        hideFlags = HideFlags.HideAndDontSave;
        name = "UI 부품과 배치";
        path = file;
        written = revision = original;
        imported = refresh;
        Undo.undoRedoPerformed += Restore;
        AssemblyReloadEvents.beforeAssemblyReload += Dispose;
    }

    void Detach()
    {
        Undo.undoRedoPerformed -= Restore;
        AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
        if (current == this) current = null;
        EditorApplication.delayCall += Dispose;
    }

    void Dispose()
    {
        if (!this) return;
        Undo.undoRedoPerformed -= Restore;
        AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
        Undo.ClearUndo(this);
        DestroyImmediate(this);
    }

    void Commit(string before, string after, string label)
    {
        if (written != before) throw new IOException("부품 원본이 변경되었습니다.");
        WriteChecked(after);
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(label);
        Undo.RegisterCompleteObjectUndo(this, label);
        revision = after;
        Undo.IncrementCurrentGroup();
        imported();
    }

    void Restore()
    {
        if (revision == written) return;
        try
        {
            if (current == this && InterfaceArtWindow.Sheet != path)
                throw new IOException("스타일시트 연결이 변경되었습니다.");
            WriteChecked(revision);
            imported();
        }
        catch (Exception e)
        {
            Warning = "UI 부품 이력 적용 중단 · " + e.Message;
            Debug.LogWarning(Warning);
            Detach();
        }
    }

    void WriteChecked(string next)
    {
        var bytes = Utf8.GetBytes(next);
        using var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var reader = new BinaryReader(file, Utf8, true);
        var old = reader.ReadBytes(checked((int)file.Length));
        if (Utf8.GetString(old) != written)
            throw new IOException("외부 변경을 보존했습니다. 최신 파일을 다시 확인하세요.");
        void Replace(byte[] data)
        {
            file.Position = 0;
            file.Write(data, 0, data.Length);
            file.SetLength(data.Length);
            file.Flush(true);
        }
        try { Replace(bytes); }
        catch { Replace(old); throw; }
        written = next;
    }

    // Explicit batch verification only. Never touches the real stylesheet.
    internal static void Verify()
    {
        var file = Path.GetTempFileName();
        var test = CreateInstance<InterfaceArtHistory>();
        try
        {
            File.WriteAllText(file, "가", Utf8);
            test.Initialize(file, "가", () => { });
            test.Commit("가", "나나", "UI 부품 검증 1");
            test.Commit("나나", "다", "UI 부품 검증 2");
            void Check(string expected)
            {
                if (Read(file) != expected) throw new InvalidOperationException("UI 부품 Undo 검증 실패 " + expected);
            }
            Undo.PerformUndo(); Check("나나");
            Undo.PerformUndo(); Check("가");
            Undo.PerformRedo(); Check("나나");
            Undo.PerformRedo(); Check("다");
            File.WriteAllText(file, "외부", Utf8);
            try { test.WriteChecked("덮어쓰기"); }
            catch (IOException) { Check("외부"); return; }
            throw new InvalidOperationException("외부 변경 감지 실패");
        }
        finally
        {
            test.Dispose();
            File.Delete(file);
        }
    }
}
