# 카오라인 Unity · P3 R14

[R14 변경 내역과 실행 방법](R14/ReleaseNotes.md) · [세이브 삭제 확인 화면](R13/DeleteSave.png)

첫 안내를 다시 확인하려면 **F9 → 저장 데이터 → 로컬 세이브 삭제… → 삭제 후 타이틀로**를 선택하고 새 게임을 시작한다. 이 작업은 현재 환경의 진행 기록과 최초 플레이 여부를 모두 지운다. 복구할 수 없으므로 보존할 기록이 있는 환경에서는 실행하지 않는다.

[게임 소개와 조작법](../README.md) · [최신 웹 플레이](https://tcdrair.github.io/KaolineUnity/) · [R14 웹 플레이](https://tcdrair.github.io/KaolineUnity/r14/) · [공개 빌드 다운로드](https://github.com/TcDRair/KaolineUnity/releases/latest)

[플레이 검토 안내](R12/Review.md)에서 스크랩 버튼 배치, 미발견 카오모지, 해금 알림, 반응 메뉴, 팔로워 그래프에 대한 확인 항목을 볼 수 있다.

## 프로젝트 열기

Unity 6000.7.1f1에서 [SampleScene](../Assets/Scenes/SampleScene.unity)을 연다. Play로 타이틀에서 시작하거나 [작업실 안내](Studio-20261228.md)에 따라 화면별 예시를 확인한다.

| 대상 | 원본과 관리 방법 |
|---|---|
| 화면 | PanelRenderer 하나에 [루트 UXML](../Assets/Resources/Kaoline/Studio.uxml)과 각 패널을 조립한다. 원본은 UI Builder에서 수정한다. |
| 스테이지 | [캠페인](../Assets/Resources/Kaoline/Campaign.asset)에 [1~8일차](../Assets/Resources/Kaoline/Stages)가 등록되어 있다. 등록과 해제는 StageAsset 인스펙터에서 한다. |
| 게시물·작성자·기호 | [공용 콘텐츠](https://github.com/TcDRair/KaolineUnity/tree/main/Assets/StageContent)를 참조한다. 한 스테이지만 바꿀 게시물은 먼저 개별 복사본으로 교체한다. |
| 문장 그림 | [그림 참조](../Assets/Resources/Kaoline/WordArtLibrary.asset)와 [원문·해시](../Assets/Resources/Kaoline/WordIndex.json)를 문장 그림 관리 창에서 함께 갱신한다. |

## 리소스 검수

[라벨 표시 예시](R12/DebugLabels.png)처럼 에디터와 Windows·WebGL 배포본에서 F9를 눌러 분류별 표시 여부를 선택하고 F8로 전체 표시를 전환한다. 샘플만 켜면 교체할 그림을 빠르게 찾을 수 있다. 집계는 필터를 적용하기 전 화면 기준이다.

그림을 추가하거나 경로를 바꾼 뒤에는 **Kaoline → Rebuild Resource Origin Manifest**로 목록을 갱신한다. 분류에 없는 그림은 샘플로 표시한다. 실험실의 스크랩 유형 힌트를 끄면 현재 퍼즐의 칸 유형 제한도 함께 해제된다.

## 검증과 배포

Windows에서 Unity Hub에 해당 버전의 Windows 및 WebGL 빌드 모듈과 Python 3을 준비한다. 저장소 루트의 깨끗한 체크아웃에서 Unity 편집기를 닫고 실행한다.

```powershell
python Tools/build_share.py
```

[배포 도구](../Tools/build_share.py)는 [Play Mode 테스트](../Tools/Test-Meeting.ps1), WebGL 및 Windows 빌드, ZIP 내부 파일과 체크섬 검증을 수행한다. 출력은 `Builds/P3/Share-날짜-커밋/Release`에 생성된다. GitHub 게시 단계는 별도다. [R14](https://github.com/TcDRair/KaolineUnity/releases/tag/p3-r14)는 `745659c`에서 빌드했고 Play Mode 테스트 179개가 통과했다.

릴리즈에는 Windows와 WebGL ZIP, 빌드 커밋 및 테스트 결과가 담긴 `manifest.json`, 두 ZIP의 `SHA256SUMS.txt`를 포함한다. WebGL ZIP은 압축을 풀어 HTTP 서버에서 제공한다. GitHub Pages에는 ZIP 내용과 `.nojekyll`을 배포한다.

## 이전 버전 검수 기록

| 버전 | 확인할 내용 |
|---|---|
| [P3 R13](https://github.com/TcDRair/KaolineUnity/releases/tag/p3-r13) | 8일차 확장, 1일차 최종 UI·애니메이션, 첫 플레이 안내와 F9 세이브 초기화 |
| [P3 R11](https://github.com/TcDRair/KaolineUnity/releases/tag/p3-r11) | 첫 두 스테이지 연속 플레이와 밤 답장 |
| [P3 R10](https://github.com/TcDRair/KaolineUnity/releases/tag/p3-r10) | 푸딩 파일럿과 수동 밤 전환 |
| [P3 R9](R9/README.md) | 리팩터링 전후 화면 일치 검증 및 기호 입력 성능 측정(`fd6b65b`) |
| [P3 R0](R0/README.md) | 공유 빌드 기준점, 저장 샘플 5종 및 패키징 절차(`c88d1cd`) |
| [P3 자유 창](Archive/P3-자유창-검수.md) | 창 이동, 크기 조절, 화면 복원 |
| [P3 푸딩](Archive/P3-푸딩-검수.md) | 달력부터 답장까지의 시연 순서 |
| [P2.4](Archive/P2.4-검수.md) | 게시 결과와 답장 피드백 |
| [P2.3](Archive/P2.3-ABC-검수.md) | A·B·C 화면 비교 |
| [P2.2](Archive/P2.2-SNS-검수.md) | SNS 피드와 대화 구성 |
| [P2](Archive/P2-푸딩-검수.md) | 푸딩 원본과 변형 판정표 |
