# 카오라인 Unity · P3 R11

[게임 소개와 조작법](../README.md) · [웹 플레이](https://tcdrair.github.io/KaolineUnity/) · [Windows와 WebGL 다운로드](https://github.com/TcDRair/KaolineUnity/releases/tag/p3-r11)

## 프로젝트 열기

Unity 6000.7.1f1에서 [SampleScene](../Assets/Scenes/SampleScene.unity)을 연다. Play로 타이틀에서 시작하거나 [작업실 안내](Studio-20261228.md)에 따라 화면별 예시를 확인한다.

| 대상 | 원본과 관리 방법 |
|---|---|
| 화면 | PanelRenderer 하나에 [루트 UXML](../Assets/Resources/Kaoline/Studio.uxml)과 각 패널을 조립한다. 원본은 UI Builder에서 수정한다. |
| 스테이지 | [캠페인](../Assets/Resources/Kaoline/Campaign.asset)이 [첫날](../Assets/Resources/Kaoline/Stages/Demo1.asset)과 [둘째 날](../Assets/Resources/Kaoline/Stages/Demo2.asset)을 참조한다. 등록과 해제는 StageAsset 인스펙터에서 한다. |
| 게시물·작성자·기호 | [공용 콘텐츠](https://github.com/TcDRair/KaolineUnity/tree/main/Assets/StageContent)를 참조한다. 한 스테이지만 바꿀 게시물은 먼저 개별 복사본으로 교체한다. |
| 문장 그림 | [그림 참조](../Assets/Resources/Kaoline/WordArtLibrary.asset)와 [원문·해시](../Assets/Resources/Kaoline/WordIndex.json)를 문장 그림 관리 창에서 함께 갱신한다. |

## 검증과 배포

Windows에서 Unity Hub에 해당 버전의 Windows 및 WebGL 빌드 모듈과 Python 3을 준비한다. 저장소 루트의 깨끗한 체크아웃에서 Unity 편집기를 닫고 실행한다.

```powershell
python Tools/build_share.py
```

[배포 도구](../Tools/build_share.py)는 [Play Mode 테스트](../Tools/Test-Meeting.ps1), WebGL 및 Windows 빌드, ZIP 내부 파일과 체크섬 검증을 수행한다. 출력은 `Builds/P3/Share-날짜-커밋/Release`에 생성된다. GitHub 게시 단계는 별도다. R11 기준으로 테스트 106개가 통과해야 한다.

릴리즈에는 Windows와 WebGL ZIP, 빌드 커밋 및 테스트 결과가 담긴 `manifest.json`, 두 ZIP의 `SHA256SUMS.txt`를 포함한다. WebGL ZIP은 압축을 풀어 HTTP 서버에서 제공한다. GitHub Pages에는 ZIP 내용과 `.nojekyll`을 배포한다.

## 이전 버전 검수 기록

| 버전 | 확인할 내용 |
|---|---|
| [P3 R10](https://github.com/TcDRair/KaolineUnity/releases/tag/p3-r10) | 푸딩 파일럿과 수동 밤 전환 |
| [P3 R9](R9/README.md) | 리팩터링 전후 화면 일치 검증 및 기호 입력 성능 측정(`fd6b65b`) |
| [P3 R0](R0/README.md) | 공유 빌드 기준점, 저장 샘플 5종 및 패키징 절차(`c88d1cd`) |
| [P3 자유 창](Archive/P3-자유창-검수.md) | 창 이동, 크기 조절, 화면 복원 |
| [P3 푸딩](Archive/P3-푸딩-검수.md) | 달력부터 답장까지의 시연 순서 |
| [P2.4](Archive/P2.4-검수.md) | 게시 결과와 답장 피드백 |
| [P2.3](Archive/P2.3-ABC-검수.md) | A·B·C 화면 비교 |
| [P2.2](Archive/P2.2-SNS-검수.md) | SNS 피드와 대화 구성 |
| [P2](Archive/P2-푸딩-검수.md) | 푸딩 원본과 변형 판정표 |
