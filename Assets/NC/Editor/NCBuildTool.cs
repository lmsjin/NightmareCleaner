using System;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 팀 배포용 빌드: Windows 64비트로 빌드하고 zip을 만든다(GitHub Releases에 올리는 용도, 저장소에는 넣지 않음).
/// 출력은 항상 프로젝트 안 Builds/ (gitignore됨)라 다른 폴더에 실수로 빌드하지 않는다.
/// 테스트 빌드: exe를 켜면 혼자 테스트(허수아비) 모드. 친구가 방 코드로 들어오면 허수아비가 자리를 넘겨 2인도 된다.
///   데이터 폴더에 표시 파일(NCBalance.SoloMarkerFile)을 넣어 켠다. 에셋 soloTest는 항상 0으로 빌드한다.
/// 정식 빌드: 표시 파일 없음(혼자 시작 불가, 출시와 같은 조건).
/// 메뉴: NC/빌드 → zip 만들기
/// </summary>
public static class NCBuildTool
{
    private const string OutputRoot = "Builds";
    private const string ExeName = "MansionClash";
    private const string BalancePath = "Assets/NC/Resources/NCBalance.asset";
    private const string SkipFolderSuffix = "_BurstDebugInformation_DoNotShip"; // 디버그 정보: 배포에 불필요

    [MenuItem("NC/빌드 → zip 만들기")]
    private static void BuildFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() == false)
        {
            return;
        }

        int kind = EditorUtility.DisplayDialogComplex("빌드 종류",
            "테스트 빌드: exe를 켜면 허수아비가 2P로 들어온다(친구가 들어오면 자리를 넘김).\n" +
            "정식 빌드: 허수아비 없음, 2명이 모여야 시작.",
            "테스트 빌드(권장)", "취소", "정식 빌드");

        if (kind == 1)
        {
            return;
        }

        bool soloDefault = kind == 0;
        string version = PlayerSettings.bundleVersion;
        string next = NextVersion(version);
        int choice = EditorUtility.DisplayDialogComplex("빌드 버전",
            $"지금 버전: {version}\n새 버전으로 올려서 빌드할까요? ({next})",
            $"{next}로 올리기", "취소", $"{version} 그대로");

        if (choice == 1)
        {
            return;
        }

        string zip = Build(bumpVersion: choice == 0, soloDefault, out string error);
        if (zip == null)
        {
            EditorUtility.DisplayDialog("빌드 실패", error, "확인");
            return;
        }

        EditorUtility.RevealInFinder(zip);
        EditorUtility.DisplayDialog("빌드 완료",
            $"{Path.GetFileName(zip)} ({new FileInfo(zip).Length / (1024f * 1024f):0.0} MB)\n" +
            (soloDefault ? "테스트 빌드: exe를 켜면 허수아비 모드\n\n" : "정식 빌드: 허수아비 없음\n\n") +
            "깃허브 저장소 → Releases → Draft a new release에서\n" +
            $"태그 v{PlayerSettings.bundleVersion}로 이 zip을 올리면 됩니다.", "확인");
    }

    /// <summary>
    /// 빌드하고 zip 경로를 돌려준다. 실패하면 null과 이유. 확인 창 없이 실행된다(스크립트에서도 호출 가능).
    /// soloDefault: 테스트 빌드(exe를 켜면 허수아비 모드).
    /// </summary>
    public static string Build(bool bumpVersion, bool soloDefault, out string error)
    {
        error = null;

        // 정식 빌드만: soloTest가 켜져 있으면 허수아비가 나오므로 거부한다(테스트 빌드는 어차피 허수아비 모드라 상관없음).
        // 메모리 값과 저장된 파일 값을 둘 다 본다(스크립트로 메모리만 바꾸면 둘이 다를 수 있다).
        NCBalance balance = AssetDatabase.LoadAssetAtPath<NCBalance>(BalancePath);
        bool savedOn = File.Exists(BalancePath) && File.ReadAllText(BalancePath).Contains("soloTest: 1");
        if (soloDefault == false && ((balance != null && balance.soloTest) || savedOn))
        {
            error = "정식 빌드인데 NCBalance의 soloTest가 켜져 있습니다(Inspector 또는 저장된 파일). 끄고 저장한 뒤 다시 빌드하세요.";
            return null;
        }

        string[] scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path);
        if (scenes.Length == 0)
        {
            error = "Build Settings에 켜진 씬이 없습니다.";
            return null;
        }

        if (bumpVersion)
        {
            PlayerSettings.bundleVersion = NextVersion(PlayerSettings.bundleVersion);
            AssetDatabase.SaveAssets();
        }

        string name = $"{ExeName}_v{PlayerSettings.bundleVersion}{(soloDefault ? "_test" : "")}_{DateTime.Now:yyyyMMdd_HHmm}";
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutputRoot));
        string folder = Path.Combine(root, name);
        string zip = folder + ".zip";
        Directory.CreateDirectory(folder);

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(folder, ExeName + ".exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });

        if (report.summary.result != BuildResult.Succeeded)
        {
            error = $"빌드 결과: {report.summary.result} (오류 {report.summary.totalErrors}개, 콘솔 확인)";
            return null;
        }

        // 테스트 빌드 표시: 데이터 폴더에 파일이 있으면 실행할 때 허수아비 모드(NCBalance.SoloBuild).
        if (soloDefault)
        {
            File.WriteAllText(Path.Combine(folder, ExeName + "_Data", NCBalance.SoloMarkerFile),
                "이 파일이 있으면 혼자 테스트(허수아비) 모드로 실행됩니다. 지우면 정식 모드(2명이 모여야 시작).\n");
        }

        ZipFolder(folder, zip);
        Debug.Log($"[NCBuildTool] 빌드 완료: {zip} ({new FileInfo(zip).Length / (1024f * 1024f):0.0} MB)");
        return zip;
    }

    /// <summary>폴더 안 파일을 zip으로 묶는다. 압축을 풀면 바로 exe가 보이도록 폴더 이름 없이 넣고, 디버그 정보 폴더는 뺀다.</summary>
    private static void ZipFolder(string folder, string zip)
    {
        if (File.Exists(zip))
        {
            File.Delete(zip);
        }

        using (FileStream stream = new FileStream(zip, FileMode.Create))
        using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(folder.Length + 1).Replace('\\', '/');
                if (relative.Split('/')[0].EndsWith(SkipFolderSuffix, StringComparison.Ordinal))
                {
                    continue;
                }

                ZipArchiveEntry entry = archive.CreateEntry(relative, System.IO.Compression.CompressionLevel.Optimal);
                using (Stream output = entry.Open())
                using (FileStream input = File.OpenRead(file))
                {
                    input.CopyTo(output);
                }
            }
        }
    }

    /// <summary>"0.1.0" → "0.1.1". 숫자가 아니면 끝에 ".1"을 붙인다.</summary>
    private static string NextVersion(string version)
    {
        string[] parts = (version ?? "0.1.0").Split('.');
        return int.TryParse(parts[parts.Length - 1], out int last)
            ? string.Join(".", parts, 0, parts.Length - 1) + "." + (last + 1)
            : version + ".1";
    }
}
