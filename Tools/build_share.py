"""Build and verify one local Windows + WebGL pair. Does not publish anything."""
import argparse
from collections import Counter
from datetime import datetime, timezone
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET
from zipfile import ZipFile, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
INPUTS = ("Assets", "Packages", "ProjectSettings", "Tools", "Docs/R0/Saves")
LICENSE = "StreamingAssets/Licenses/GowunDodum-OFL.txt"


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT, encoding="utf-8").strip()


def check_source(commit):
    # Unity rewrites some Windows checkout files with LF. Compare actual Git
    # content, including staged changes, and still reject new build inputs.
    changes = "\n".join(filter(None, (
        git("diff", "--name-only", "HEAD", "--", *INPUTS),
        git("diff", "--cached", "--name-only", "--", *INPUTS),
        git("ls-files", "--others", "--exclude-standard", "--", *INPUTS),
    )))
    if changes or git("rev-parse", "HEAD") != commit:
        raise RuntimeError("Commit build inputs before sharing, and keep HEAD fixed.\n" + changes)


def digest(path):
    h = sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(block)
    return h.hexdigest()


def run(args, log, **env):
    print(f"Running {log.relative_to(ROOT)}", flush=True)
    result = subprocess.run(args, cwd=ROOT, env={**os.environ, **env},
                            creationflags=subprocess.CREATE_NO_WINDOW)
    if result.returncode:
        raise RuntimeError(f"Exit {result.returncode}. See {log}")


def test(editor, job):
    folder = job / "PlayMode"
    run(["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
         ROOT / "Tools/Test-Meeting.ps1", "-UnityPath", editor,
         "-ResultsDirectory", folder, "-Win64"], folder / "editor.log")
    report = folder / "results.xml"
    root = ET.parse(report).getroot()
    cases = root.findall(".//test-case")
    required = Counter({
        "CalendarAndFeedGeometry": 3,
        "PublishedDayResumesWithoutDoubleScoring": 1,
        "MissingEarlierDayDoesNotOfferABlankRun": 1,
        "SuspicionIsBoundedAfterEveryDecision": 3,
        "UnsupportedLegacyDaysAreRejectedAndCurrentProgressClampsBeforeLastReply": 1,
        "UploadedPostOwnsConversationAndRetainsItsContent": 1,
        "SettingsExitSavesBeforeQuit": 1,
        "AssetCopyPreservesCampaignAndBindsMediaWithoutLeaking": 1,
        "DraftPreviewValidatesCustomCutPaths": 1,
        "DelayedMotionCanSeekAndFinishWithoutChangingTheSource": 4,
        "RejectsR0Save": 5,
        "PreviousManualEveningSaveKeepsItsPair": 1,
        "RabbitAndBerryFinishInOrder": 3,
        "DesktopUsesStageClues": 3,
        "VariableScrapsSurviveEveryPhase": 3,
        "MenuResumesThroughCalendarAndResetCanBeCancelled": 1,
        "DebugDeleteRestoresFirstPlayWithoutChangingSettings": 1,
        "FirstPlayFollowsDollAndPersistsLessons": 1,
        "DayOneReviewCoversRejectAndEarlyReturn": 1,
        "SpecialRouteStartsNextDayAndOnlyIntroducesItselfOnce": 1,
        "BadEndingStopsTheCalendarAndKeepsTheLastRecord": 1,
        "TwentyDaysReplayToFinalRecord": 2,
        "WindowsPointerAndKeyboardCompleteRabbitDay": 1,
    })
    missing = required - Counter(case.get("methodname") for case in cases)
    if (root.get("result") != "Passed" or len(cases) < 106 or missing
            or any(case.get("result") != "Passed" for case in cases)):
        raise RuntimeError(f"Incomplete PlayMode checks. Missing: {dict(missing)}. See {report}")
    return {"passed": len(cases), "failed": 0, "skipped": 0, "report_sha256": digest(report)}


def build(editor, job, target):
    folder = job / target
    log = job / (target + ".log")
    run([editor, "-batchmode", "-quit", "-projectPath", ROOT, "-buildTarget", target,
         "-executeMethod", "MeetingBuild.BuildCombined", "-logFile", log],
        log, KAOLINE_BUILD_OUTPUT=str(folder))
    status = (folder / "results.txt").read_text(encoding="utf-8-sig").strip()
    match = re.fullmatch(r"Desktop Succeeded 0 errors 0 warnings \S+s ([0-9a-fA-F]{32}) (.+)", status)
    output = folder / "Desktop"
    expected = output / "Kaoline.exe" if target == "Win64" else output
    if not match or Path(match[2]).resolve() != expected.resolve():
        raise RuntimeError(f"Unexpected build report: {status}")
    return match[1]


def package(source, archive, guid, windows):
    with ZipFile(archive, "x", ZIP_DEFLATED, compresslevel=5) as z:
        for path in sorted(source.rglob("*")):
            rel = path.relative_to(source)
            if (not path.is_file() or any("DontShip" in part or "BurstDebug" in part for part in rel.parts)
                    or path.suffix.lower() in {".pdb", ".log", ".cs", ".md", ".dbg"}):
                continue
            z.write(path, rel.as_posix())
    with ZipFile(archive) as z:
        bad = z.testzip()
        if bad:
            raise ValueError(f"CRC error in {bad}")
        if windows:
            required = ["Kaoline.exe", "UnityPlayer.dll", "Kaoline_Data/" + LICENSE,
                        "Kaoline_Data/Managed/Kaoline.Runtime.dll"]
            if f"build-guid={guid}" not in z.read("Kaoline_Data/boot.config").decode().splitlines():
                raise ValueError("Windows build GUID mismatch")
        else:
            html = z.read("index.html").decode("utf-8")
            refs = re.findall(r'buildUrl\s*\+\s*"/([^"]+)"', html)
            if sorted(refs) != ["Desktop.data", "Desktop.framework.js", "Desktop.loader.js", "Desktop.wasm"]:
                raise ValueError("Check the uncompressed WebGL template and loader references")
            required = [LICENSE, *("Build/" + name for name in refs)]
        for name in required:
            if z.getinfo(name).file_size == 0:
                raise ValueError(f"Empty file: {name}")
    return {"file": archive.name, "guid": guid, "sha256": digest(archive), "bytes": archive.stat().st_size}


def main():
    version = (ROOT / "ProjectSettings/ProjectVersion.txt").read_text().splitlines()[0].split()[1]
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity", type=Path, default=Path(os.environ["ProgramFiles"]) /
                        "Unity/Hub/Editor" / version / "Editor/Unity.exe")
    args = parser.parse_args()
    editor = args.unity.resolve(strict=True)
    commit = git("rev-parse", "HEAD")
    check_source(commit)
    stamp = datetime.now(timezone.utc).strftime("%Y%m%d-%H%M%SZ")
    job = ROOT / "Builds/P3" / f"Share-{stamp}-{commit[:10]}"
    job.mkdir(parents=True)
    tests = test(editor, job)
    guids = {}
    # Finish on Windows so subsequent editor input tests run on the intended platform.
    for target in ("WebGL", "Win64"):
        check_source(commit)
        guids[target] = build(editor, job, target)
    check_source(commit)

    staging = job / "Packaging"
    staging.mkdir()
    packages = []
    for target, label in (("Win64", "Windows"), ("WebGL", "WebGL")):
        packages.append(package(job / target / "Desktop", staging / f"Kaoline-P3-{label}.zip",
                                guids[target], target == "Win64"))
    manifest = {"commit": commit, "unity": version, "started_utc": stamp,
                "tests": tests, "packages": packages}
    (staging / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    (staging / "SHA256SUMS.txt").write_text(
        "".join(f"{p['sha256']}  {p['file']}\n" for p in packages), encoding="ascii")
    staging.rename(job / "Release")
    print("Verified", job / "Release")


if __name__ == "__main__":
    main()
