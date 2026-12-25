# P3 공유 빌드 기준점

[리팩터링 완료본과 검증 결과](../R9/README.md)에서 최신 패키지와 성능 측정 기록을 확인할 수 있다.

2026년 12월 25일 17시 59분에 생성한 로컬 Windows 플레이어를 기준으로 삼는다. Git 태그 `p3-r0-baseline`은 이때의 게임 소스와 기존 테스트 25건을 담은 커밋 `c88d1cda50bbf56218e4983d7a8d2b5221eb384f`를 가리킨다. 기준점 이후 추가한 검증 도구는 현재 브랜치에서 실행한다.

| 항목 | 기준값 |
|---|---|
| Unity | 6000.7.1f1 (d6f3d73be958) |
| 원본 빌드 GUID | `903b5af5f5e04e9d91611ec8746d0703` |
| 원본 Kaoline.Runtime.dll SHA-256 | `710A43DA75EA339F2C084EC0FF698E7848DB4CAB5626AC3A0C138C878CA97BA4` |
| PlayMode | 통과 25, 실패 0, 건너뜀 0 |
| 스테이지 | `pudding-pilot` · `2026.12.24-2` |

[원본 실행 파일](../../Builds/P3/20261225-085856-StandaloneWindows64/Desktop/Kaoline.exe), [테스트 결과](../../Builds/P3/R0-c88d1cd/OriginalResults.xml), [검수 이미지 30장](../../Builds/P3/R0-c88d1cd/OriginalScreens)은 해당 PC의 로컬 보관본이다. [주요 화면 14장](Screens)과 [저장 샘플 5개](Saves)는 Git에도 보관한다.

## 변경 전후 비교

[타이틀](Screens/Desk-Title.png) · [피드](Screens/Desk-Feed.png) · [실패한 조합](Screens/Desk-Warning.png) · [작성](Screens/Desk-Draft.png) · [밤 답장](Screens/Desk-Inline.png) · [그래프](Screens/Desk-Graph.png) · [하루 정산](Screens/Desk-Review.png)

기존 PlayMode 시나리오에서 진행 저장 버튼을 누른 직후 테스트용 슬롯의 JSON을 추출했다. 샘플은 고정하고 현재 버전의 이어하기 메뉴를 통해 읽는다. 테스트가 끝나면 원래 슬롯을 복구한다.

| 샘플 | 확인할 동작 |
|---|---|
| [detail](Saves/detail.json) | PT101의 게시물 상세 화면에서 스크랩 가능 |
| [miss](Saves/miss.json) | PT104와 PT103의 실패 조합을 복원하고 두 번째 취소 후 다른 글 선택 가능 |
| [draft](Saves/draft.json) | LOVE와 PUDDING을 복원하고 게시하면 팔로워 60명 |
| [night](Saves/night.json) | 빈 기호로 게시한 뒤 밤부터 재개하며 팔로워 40명 |
| [reply](Saves/reply.json) | 30개 기호와 F105 답장 결과를 복원하며 팔로워 75명, 중복 답장 차단 |

Windows PowerShell에서 Unity 에디터를 닫고 프로젝트 루트에서 실행한다. 화면 비교가 필요하면 새 폴더를 지정한다.

```powershell
$env:KAOLINE_CAPTURE_DIR = (New-Item -ItemType Directory -Path ("Logs/Review-" + (Get-Date -Format yyyyMMdd-HHmmss))).FullName
try { .\Tools\Test-Meeting.ps1 } finally { Remove-Item Env:KAOLINE_CAPTURE_DIR }
```

기존 25건과 저장 호환성 5건을 모두 확인한다. 이미지 파일이 다르면 같은 해상도에서 글자, 잘림, 창 위치, 선택 상태를 비교한다. 렌더러나 폰트 환경에 따라 픽셀 단위 차이가 생길 수 있다.

## Windows와 WebGL 공유본 생성

Unity Hub에서 프로젝트 버전에 맞는 Windows 및 WebGL 빌드 모듈을 설치한다. Git, Python 3.9 이상, Windows PowerShell이 필요하다. Unity 에디터를 닫고 빌드 입력을 커밋한 뒤 프로젝트 루트에서 실행한다.

```powershell
python Tools/build_share.py
```

Unity 경로가 다르면 `--unity "D:\Unity\Editor\Unity.exe"`로 같은 버전의 에디터를 지정한다. [공유 도구](../../Tools/build_share.py)는 매 실행마다 `Builds/P3/Share-<UTC 시각>-<커밋>`을 만든다.

1. [에디터 PlayMode 검사](../../Tools/Test-Meeting.ps1)를 실행한다. 실패, 건너뜀, 필수 검사 누락 시 중단한다.
2. [MeetingBuild](../../Assets/Editor/MeetingBuild.cs)로 WebGL과 Windows를 차례로 생성한다. 마지막 대상은 Win64다. 각 단계가 끝날 때 커밋과 빌드 입력의 변경 여부를 검사한다.
3. 오류나 경고가 있는 빌드는 제외한다. 두 ZIP에서 CRC와 필수 파일, 폰트 라이선스를 확인한다. Windows의 빌드 GUID와 WebGL의 로더 참조도 점검한다.
4. 검사가 끝나면 `Release`에 두 ZIP, `manifest.json`, `SHA256SUMS.txt`가 나타난다. 실행 기록과 테스트 XML은 상위 작업 폴더에 남는다.

실패한 작업 폴더는 진단용으로 보존한다. 공유할 때는 한 번의 실행에서 완성한 `Release`만 사용한다. Windows는 전체 압축을 풀어 실행하고, WebGL은 압축을 풀어 HTTP 정적 서버에서 제공한다. 이 명령은 업로드와 배포를 수행하지 않는다. P2 비교용 `package_meeting.py`는 기존 용도로 유지한다.
