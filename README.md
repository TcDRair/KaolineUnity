# 카오라인 · Kaoline

낮에는 피드에서 오늘의 트렌드를 찾아 게시물을 만들고, 밤에는 카오모지로 팬들에게 답장합니다. 사진 속 작은 물건부터 댓글 끝의 기호까지, 무엇을 오릴지 골라 보세요.

**[브라우저에서 플레이](https://tcdrair.github.io/KaolineUnity/)** · [공개 빌드 다운로드](https://github.com/TcDRair/KaolineUnity/releases/latest)

## 가위를 누르고, 원하는 조각을 오리세요

![첫날 피드에서 가위를 켜고 구름 조각을 선택하면 절취선을 따라 오려져 스크랩 창에 붙는 과정](Docs/R12/Scrap.gif)

| 3일차 낮 · 해시태그도 단서가 됩니다 | 5일차 밤 · 사진이 달린 댓글에 답장합니다 |
|---|---|
| [![가위로 선택할 수 있는 기호와 해시태그에 분홍색 절취선이 표시된 피드](Docs/R12/Feed.png)](Docs/R12/Feed.png) | [![팬이 첨부한 사진과 오른쪽 카오모지 선택 창](Docs/R12/Night.png)](Docs/R12/Night.png) |

## 플레이 방법

1. 타이틀의 재생 버튼을 누르고 달력에서 첫날을 시작합니다.
2. 게시물 상단의 가위를 누르면 오릴 수 있는 조각에 절취선이 나타납니다. 조각을 눌러 스크랩하고, 빼고 싶으면 스크랩 창에서 다시 누르세요.
3. 칸을 채우고 연필을 눌러 조합을 확인합니다. 정답을 맞히면 기호로 글을 작성해 게시하세요. 글에 넣는 이모지는 팔로워와 의심도에 영향을 주지 않습니다.
4. 달을 눌러 밤으로 넘어갑니다. 팬에게 답장할 카오모지를 고르고 하루 정산에서 팔로워와 의심도 변화를 확인하세요.

피드와 댓글을 천천히 읽어 보세요. 새로운 카오모지를 발견하면 알림이 뜹니다. 놓치고 지나간 카오모지는 입력창에 **미발견**으로 표시되며 아직 사용할 수 없습니다.

Windows에서는 ZIP을 **모두 압축 해제**한 뒤 `Kaoline.exe`를 실행하세요. 브라우저와 Windows의 저장 기록은 서로 공유되지 않습니다. 이전 푸딩 파일럿의 저장 기록은 호환되지 않습니다.

<details>
<summary>P3 R12 변경 내역</summary>

3~6일차를 추가했습니다. 게시물과 댓글에서 사진과 기호를 개별로 스크랩할 수 있습니다. 카오모지 발견 알림과 미발견 표시, 밤 답장의 사진 확대와 인용을 추가했습니다. [GitHub Pages 검토본](https://tcdrair.github.io/KaolineUnity/r12/)과 Windows 배포본에서 **F9**로 디버그 창을 열고 닫습니다. **F8**로 리소스 라벨을 켜거나 끕니다. 창에서 샘플·시안·시안(UI)·정식을 각각 표시하거나 숨길 수 있습니다. [패치노트](Docs/R12/ReleaseNotes.md)

[![피드 위에 샘플과 시안(UI) 라벨이 보이고 오른쪽에 분류별 표시 설정이 열린 화면](Docs/R12/DebugLabels.png)](Docs/R12/DebugLabels.png)

</details>

## 개발과 콘텐츠 제작

Unity **6000.7.1f1**에서 [SampleScene](Assets/Scenes/SampleScene.unity)을 여세요. Hierarchy의 **00 Kaoline 작업실**에서 스테이지와 시점을 선택하면 Game 뷰에서 결과를 볼 수 있습니다.

- [프로젝트 구성과 빌드](Docs/README.md)
- [작업실과 스테이지 편집](Docs/Studio-20261228.md)
- [Gowun Dodum 글꼴 라이선스](Assets/StreamingAssets/Licenses/GowunDodum-OFL.txt)
