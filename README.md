# 대한독립전쟁 (유니티)

1920년 만주에서 시작해 1945년 8월 15일까지 이어지는 턴제 전략 게임이다. 결말은 세 갈래로 나뉜다(`Docs/기획_엔딩분기.md`). 웹 시험판(`../game`)의 규칙을 C#으로 다시 썼다.

## 바로 플레이하기

1. Unity Hub에서 **Add > Add project from disk**를 누르고 이 폴더(`IndependenceWar_Unity`)를 고른다.
2. **Unity 6000.3.7f1**로 연다.
3. 에디터 위쪽의 **▶(Play)** 를 누른다. 어떤 씬을 열어 두었든 `Main` 씬에서 시작한다.

Game 창의 화면비는 16:9를 권한다. 창이 작으면 글씨도 작아지니 **Maximize**로 키우면 좋다.

## 폴더

| 위치 | 내용 |
|---|---|
| `Assets/Scenes/Main.unity` | 하나뿐인 씬. 카메라와 `게임` 오브젝트(`GameApp`)만 있고 화면은 코드가 만든다 |
| `Assets/Scripts/Core` | 규칙. 유니티에 기대지 않는 순수 C# (`GameSession`, `BattleSim` 등) |
| `Assets/Scripts/Runtime` | 화면, 전투 연출, 소리, 저장 (`App`, `UI`, `Battle`, `Audio`) |
| `Assets/Scripts/Editor` | 그림 가져오기 설정, 글꼴 굽기, 메뉴 |
| `Assets/Resources/Data` | 인물, 고을, 세력, 사건, 전투, 대사 (JSON) |
| `Assets/Resources/UI/Game.uss` | 화면 모양 (UI Toolkit) |
| `Assets/Resources/Art`, `Audio`, `Fonts` | 그림, 소리, 글꼴 |
| `Assets/Tests/EditMode` | 규칙 테스트 |

## 자주 고칠 곳

- **난이도와 수치:** `Resources/Data/balance.json`
- **특수작전과 병과:** `Resources/Data/army.json`
- **인물 능력과 소개:** `Resources/Data/characters.json`
- **사건과 선택지:** 1920년은 `Resources/Data/events.json`, 1921년부터는 `Resources/Data/history.json`, 단체 개편은 `Resources/Data/reforms.json`
- **결말의 조건과 의거의 목표:** `Resources/Data/endings.json`
- **초상 바꾸기:** `Resources/Art/Portraits`에서 같은 이름의 파일을 갈아 끼운다.

글을 고쳐 새 글자가 들어갔다면 메뉴 **대한독립전쟁 > 글꼴 다시 굽기**를 한 번 누른다. 누르지 않아도 예비 글꼴(본문 굵기)로 글자는 나온다.

글꼴은 페이퍼로지(SIL OFL 1.1)다. 본문은 5Medium, 제목과 숫자는 7Bold, 첫 화면 제목은 8ExtraBold로 굽는다. 굵기는 `Assets/Scripts/Editor/FontBaker.cs`에서 바꾸고 다시 굽는다. 나머지 굵기의 파일도 `Assets/Resources/Fonts`에 있다.

## 메뉴 "대한독립전쟁"

- 메인 씬 열기
- 언제나 메인 씬에서 플레이 (끄면 열어 둔 씬에서 시작한다)
- 저장 폴더 열기
- 메인 씬과 화면 설정 다시 만들기
- 글꼴 다시 굽기

## 테스트

**Window > General > Test Runner > EditMode > Run All**

주인공 방식과 난이도별로 한 판을 끝까지 돌려 보고, 저장과 이어하기, 세 결말의 조건, 직급별 권한, 화면에 나오는 글의 한자, 빠진 그림을 검사한다.
