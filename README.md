# PKHeX 모바일 (안드로이드)

[PKHeX Mobile](https://github.com/Angelblaster/PKHeX-Android)의 기능(세이브 편집 · ALM 자동 적법화 · LiveHeX)을 그대로 쓰면서,
**화면(UI)을 처음부터 새로 만든** 두 번째 버전이에요. 두 앱은 패키지 이름이 달라서 한 기기에 같이 설치할 수 있어요.

- 앱 이름 **PKHeX 모바일** · 패키지 `io.github.angelblaster.pkhexmobile2` (저장소 PKHeX-Android2)
- 기반: [kwsch/PKHeX](https://github.com/kwsch/PKHeX) `PKHeX.Core` + [santacrab2/PKHeX-Plugins](https://github.com/santacrab2/PKHeX-Plugins) `AutoMod`·`Injection`
- UI: Avalonia 12 (Fluent2 위에 직접 만든 테마·컨트롤), 글꼴 SUIT

## 기준 기기

| 기기 | 화면 (dp) | 배치 |
| --- | --- | --- |
| 갤럭시 Z 폴드2 **접힘(커버 화면)** | 약 320 × 860 | **홈 허브** → 박스 → 편집기로 한 화면씩 들어갔다 나오기 (뒤로 버튼으로 돌아오기) |
| 갤럭시 탭 S8 울트라 14.6" **가로** | 1480 × 924 | **왼쪽 레일** + 왼쪽 박스 \| 오른쪽 편집기 카드 2열 (한 화면에서 고르고 바로 고치기) |
| 갤럭시 탭 S8 울트라 **세로** | 924 × 1480 | 레일 + 위 박스 / 아래 편집기 카드 2열 |
| 폴드2 **펼침** 등 중간 크기 | 약 884 × 768 | 레일 + 좁은 박스 \| 편집기 |

화면 폭이 600dp 를 넘으면 자동으로 태블릿 배치로 바뀌어요. 접었다 펴도 편집 중인 내용은 그대로예요.

## 새 UI 의 특징

- **바닷바람 테마**: 깊은 청록 + 산호색, 라이트/다크/시스템 (설정에서 선택)
- **검색되는 고르기 창**: 포켓몬·기술·아이템·장소처럼 수백~수천 개 목록을 콤보박스 대신 검색 창으로. **초성 검색** 지원 (`ㅍㅋㅊ` → 피카츄, `피ㅋ` 처럼 섞어도 OK)
- **편집 위치 기억**: 박스 칸을 누르면 그 칸이 '편집 위치'가 되고, [칸에 저장]은 항상 원래 칸에 써요 (박스를 넘겨도 다른 박스에 잘못 써지지 않음). 편집기에서 ◀ ▶ 로 같은 박스의 이전/다음 포켓몬으로 바로 이동
- **칸마다 적법성 표시**: 박스 칸에 부적법이면 빨간 점, 박스 머리에 '부적법 n' (백그라운드 검사)
- **편집기 카드**: 좁은 화면은 [기본 · 능력치 · 기술 · 만남 · 기타 · 적법성] 칩으로 한 묶음씩, 넓은 화면은 모든 카드를 2~3열로 한눈에
- **여러 열 목록**: 가방·도감·이상한 소포·만남 검색 결과가 태블릿에서는 2~4열 (보이는 줄만 만들어서 가벼움)
- **되돌릴 수 없는 작업은 확인**: 칸 지우기, 도감 모두 지우기, 살아있는 도감 덮어쓰기, 저장 안 한 세이브 위에 다른 파일 열기
- 안드로이드 **뒤로 버튼**: 열린 창 닫기 → 이전 화면 → 홈 순서

## 기능 (원본과 같은 로직)

| 구분 | 내용 |
| --- | --- |
| 세이브 | 열기(SAF), 원본에 덮어쓰기, 다른 이름으로 저장, 게임별 빈 세이브, pk 파일 열기/내보내기 |
| 박스 | 박스/파티 전환, 옮기기(두 칸 맞바꾸기), 지우기, 빈 칸에 넣기, 다른 칸에 복사 |
| 편집 | 종류·닉네임·레벨·성격/민트·특성·물건·폼·볼·친밀도·언어·테라스탈·성별·알·경험치, PID/EC, 이로치, 마크, 소유자, 추억 |
| 능력치 | 종족값 막대, 개체값/노력치, 실수치, 성격 보정 색, 대단한 특훈, 잠재파워(최대 개체값으로 맞추기) |
| 기술 | 기술 4개 + 포인트업, 떠올리기 기술, 추천 기술 |
| 적법성 | 실시간 검사 + 한국어 보고서, ALM 적법화, 적법한 리본 모두 달기/떼기 |
| 가방 · 도감 | 1세대 ~ Z-A |
| 이상한 소포 · 만남 검색 | 생성 결과로 적법성 검사 → 기본 '적법만 보기' |
| ALM | 쇼다운 세트 → 적법 포켓몬, 박스 일괄 적법화, 박스 쇼다운 복사, 살아있는 도감 |
| LiveHeX | sys-botbase(스위치)/NTR(3DS) 접속, 칸·박스 읽기/쓰기, 가방·도감 블록, SaltyNX·Tesla·dmnt 충돌 감지 |

## 빌드

### GitHub Actions (권장)
`Build APK (PKHeX 모바일)` 워크플로가 main 에 푸시할 때마다 APK 를 만들어 **Actions → 실행 결과 → Artifacts** 에 올려요.
- **수동 실행**(Run workflow)에서 `bleeding_edge` 를 켜면 PKHeX / PKHeX-Plugins 최신 master 로 빌드해요.
- 버전: 루트 `VERSION` (지금 `1.0`) + Actions 실행 번호 → `PKHeX-Mobile2-1.0.N.apk`
- `v1.0.0` 같은 태그를 푸시하면 Releases 에 APK 가 붙어요.
- (선택) 같은 키로 서명하려면 저장소 Secrets 에 `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS` 를 넣어 주세요.

### 로컬
```bash
git clone --recursive https://github.com/Angelblaster/PKHeX-Android2
dotnet workload install android
dotnet publish src/PKHeX.Mobile.Android -c Release -f net10.0-android
# 데스크톱으로 화면 확인: dotnet run --project src/PKHeX.Mobile.Desktop
```

## 화면 미리보기 · 회귀 검사 (`tools/Preview`)
```bash
dotnet run -c Release --project tools/Preview -- shots      # 폴드2 커버 / 탭 S8 울트라 크기 스크린샷 (shots/*.png)
ONLY=fold_box,s8u_land dotnet run -c Release --project tools/Preview -- shots
BOXTEST=1  dotnet run -c Release --project tools/Preview    # 편집 위치 저장 · 옮기기 · 빈 칸 넣기
GENDERTEST=1 dotnet run -c Release --project tools/Preview  # 불가능한 성별·종 바꾸기·PID/이로치 다시 뽑기가 멈추지 않는지
DEXTEST=1  dotnet run -c Release --project tools/Preview    # 게임별 살아있는 도감 적법성
BAGTEST=1  dotnet run -c Release --project tools/Preview    # 가방 편집 → 세이브 반영 왕복
DEXEDIT=1  dotnet run -c Release --project tools/Preview    # 도감 완성/지우기/종별 편집
GIFTTEST=1 dotnet run -c Release --project tools/Preview    # 이상한 소포 생성 → 적법성 / '적법만 보기' 일치
ENCTEST=1  dotnet run -c Release --project tools/Preview    # 만남 검색 → 생성 → 적법성 / 불일치
```

## 구조
```
external/PKHeX            (submodule) PKHeX.Core 소스, 스프라이트
external/PKHeX-Plugins    (submodule) ALM / LiveHeX 소스
src/Lib/*                 위 소스를 PKHeX.Core 소스에 묶어 컴파일하는 래퍼 (안드로이드용 ModLogic 줄바꿈 패치 포함)
src/PKHeX.Mobile
  ViewModels/             기능 로직 (원본 앱과 공유하는 부분 + 화면 이동·고르기 창·확인 창)
  Views/                  새 화면 (ShellView, HomeView, BoxPane, EditorView, BagView, DexView …)
  Controls/               새 컨트롤 (PickerField, NumberBox, MasonryPanel, FormGrid, SquareGrid, ChunkedList, LineIcon …)
  Theme/                  색(Palette), 컨트롤 모양(Controls), 아이콘(Icons — tools/art/make_icons.py 로 생성)
src/PKHeX.Mobile.Android  안드로이드 앱
src/PKHeX.Mobile.Desktop  데스크톱 미리보기
tools/Preview             기기 크기 스크린샷 + 회귀 검사
tools/art                 앱 아이콘 · 선 아이콘 생성 스크립트 (모두 직접 그린 원본 도형)
```

## 라이선스
GPL-3.0 (PKHeX 와 동일). PKHeX-Plugins 는 MIT, SUIT 글꼴은 OFL-1.1 이에요.
이 앱은 비공식 팬 프로젝트이며 Nintendo / The Pokémon Company / Game Freak 와 관련이 없어요. 본인이 소유한 게임과 세이브에만 사용해 주세요.
