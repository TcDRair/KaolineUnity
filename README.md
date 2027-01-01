# 카오라인 · Kaoline

낮에는 피드에서 단서를 오려 게시물을 만들고, 밤에는 카오모지로 팬들에게 답장합니다. **P3 R14에서는 첫 8개 스테이지를 플레이할 수 있으며, R13 피드백을 바탕으로 도트 UI와 피드·스크랩·답장 경험을 개선했습니다.**

**[브라우저에서 플레이](https://tcdrair.github.io/KaolineUnity/)** · [Windows 다운로드](https://github.com/TcDRair/KaolineUnity/releases/download/p3-r14/Kaoline-P3-Windows.zip) · [P3 R14 릴리즈](https://github.com/TcDRair/KaolineUnity/releases/tag/p3-r14)

첫 플레이에서는 오프닝과 닉네임 입력 후 1~3일차에 안내가 나옵니다. [R14 변경 내역과 실행 방법](Docs/R14/ReleaseNotes.md)을 확인하세요.

## 조각별 스크랩

![첫날 피드에서 가위를 켜고 구름 조각을 선택하면 절취선을 따라 오려져 스크랩 창에 붙는 과정](Docs/R12/Scrap.gif)

| 3일차 낮 · 해시태그도 단서가 됩니다 | 5일차 밤 · 사진이 달린 댓글에 답장합니다 |
|---|---|
| [![가위로 선택할 수 있는 기호와 해시태그에 분홍색 절취선이 표시된 피드](Docs/R12/Feed.png)](Docs/R12/Feed.png) | [![팬이 첨부한 사진과 오른쪽 카오모지 선택 창](Docs/R12/Night.png)](Docs/R12/Night.png) |

## 플레이 방법

1. 타이틀의 재생 버튼을 누르고 달력에서 첫날을 시작합니다.
2. 게시물 상단의 가위를 누르면 오릴 수 있는 조각에 절취선이 나타납니다. 원하는 조각을 눌러 스크랩합니다. 스크랩 창에서 조각을 다시 누르면 뺄 수 있습니다.
3. 칸을 채우고 연필을 눌러 조합을 확인합니다. 정답을 맞히면 기호로 글을 작성해 게시합니다. 글을 꾸미는 이모지는 팔로워와 의심도에 영향을 주지 않습니다.
4. 달을 눌러 밤으로 넘어갑니다. 카오모지로 팬에게 답장한 뒤 하루 정산에서 팔로워와 의심도 변화를 확인합니다.

피드와 댓글에서 새 카오모지를 발견하면 알림이 뜹니다. 놓친 카오모지는 입력창에 **미발견**으로 표시되며 발견하기 전에는 사용할 수 없습니다.

Windows에서는 ZIP을 **모두 압축 해제**한 뒤 `Kaoline.exe`를 실행합니다. 브라우저와 Windows의 저장 기록은 서로 공유되지 않습니다.

<details>
<summary>P3 R12 변경 내역</summary>

3~6일차를 추가했습니다. 댓글 사진과 카오모지, 이모지, 해시태그도 스크랩할 수 있습니다. 카오모지 발견 알림과 미발견 표시를 추가했고, 밤에는 팬이 첨부한 사진을 확대하거나 인용한 글을 확인할 수 있습니다. 웹과 Windows에서 **F9**로 디버그 창을 열고 닫으며 **F8**로 리소스 라벨을 켜거나 끕니다. 브라우저에서는 게임 화면을 먼저 클릭합니다. [전체 변경 내역](https://github.com/TcDRair/KaolineUnity/releases/tag/p3-r12)

[![피드 위에 샘플과 시안(UI) 라벨이 보이고 오른쪽에 분류별 표시 설정이 열린 화면](Docs/R12/DebugLabels.png)](Docs/R12/DebugLabels.png)

</details>

## 개발과 콘텐츠 제작

Unity **6000.7.1f1**에서 [SampleScene](Assets/Scenes/SampleScene.unity)을 여세요. Hierarchy의 **00 Kaoline 작업실**에서 스테이지와 시점을 선택하면 Game 뷰에서 결과를 볼 수 있습니다.

- [프로젝트 구성과 빌드](Docs/README.md)
- [작업실과 스테이지 편집](Docs/Studio-20261228.md)
- [Gowun Dodum 글꼴 라이선스](Assets/StreamingAssets/Licenses/GowunDodum-OFL.txt)
