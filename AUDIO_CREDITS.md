# 황소 경기장 음악과 효과음

## 배경음악

조르주 비제의 《카르멘》 1막 서곡 중 ‘투우사의 행진’이 나오는 [Musopen 연주 녹음](https://commons.wikimedia.org/wiki/File:Carmen_-_Prelude_to_Act_1.ogg)을 사용합니다. 위키미디어 공용에 [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)으로 공개된 [원본 OGG](https://upload.wikimedia.org/wikipedia/commons/9/9f/Carmen_-_Prelude_to_Act_1.ogg) 전체를 `Assets/Audio/CarmenPrelude.ogg`에 저장했습니다. 길이는 약 2분 5초입니다.

`Assets/Resources/ArenaMusic.asset`에서 **Volume**을 조절합니다. 기본값은 0.32이며, 곡을 교체하려면 **Clips**의 첫 번째 항목을 바꾸고 다시 플레이합니다. 로비에서 입력하면 음악이 시작되고, 경기와 다음 스테이지 입장까지 끊김 없이 이어집니다. 곡이 끝나면 처음부터 반복합니다. 승리 문구가 나오기 직전이나 패배 연출이 시작될 때 0.4초에 걸쳐 음악이 잦아듭니다. 승패 화면에서 재시작하면 음악도 처음부터 재생됩니다.

## 효과음

`Assets/Resources/ArenaSounds` 아래의 **SoundClip 16개**가 `Assets/Audio`의 WAV 18개를 참조합니다. 경기 중 대시 심장박동은 `BullDashFocus`에서 합성합니다.

투우사나 연습용 더미에 대시가 명중하면 `Hit`에 `DashBoom`이 한 번 겹쳐서 납니다. 새 충격음만 조절하려면 `DashBoom.asset`의 **Volume**을 바꾸세요. 기본값은 0.52입니다. 이 소리는 기존 철문과 벽돌 소리 일부에 저음과 짧은 잔향을 더해 만들었습니다.

## Unity에서 소리 바꾸기

Project 창에서 해당 `.asset`을 선택합니다. 예를 들어 `Hoof.asset`의 **Clips**에 발굽 소리 세 개가 순서대로 들어 있습니다. 다른 음원을 이 목록에 끌어 놓으면 다음 재생부터 적용됩니다.

| Inspector 항목 | 조정 방법 |
| --- | --- |
| Clips | 한 개 이상 지정합니다. 여러 개면 순서대로 번갈아 재생합니다. |
| Volume | 기본 음량을 0~1 사이로 조절합니다. 0이면 해당 효과음이 꺼집니다. |
| Base Pitch | 기본 재생 속도와 음높이를 함께 조절합니다. 기본값은 1이고 발굽은 0.82입니다. |
| Pitch Variation | 소리가 날 때마다 피치가 달라지는 폭입니다. 0.05이면 기준에서 최대 ±5% 변합니다. |
| Minimum Interval | 같은 소리를 다시 재생하기까지 기다릴 초 단위 시간입니다. 펜스 여러 칸이 한 번에 부서질 때 중복 재생을 줄입니다. |

파일 이름은 `ArenaAudio.cs`의 `ArenaCue` 항목과 일치해야 합니다. 기존 이름과 경로를 유지하면서 **Clips**의 참조를 교체하세요. 새 에셋은 Create → Bull Fighting → Sound Clip에서 만듭니다.

## 장면별 재생 시점

| 장면 | SoundClip |
| --- | --- |
| 철문, 투우사와 황소 입장, START 천 | GateOpen, Cheer, Snort, Hoof, Cape, Dash, Fence, DashBoom, Fall |
| 주행, 대시, 착지 | Hoof, Dash, Fall |
| 대시 명중 | Hit, DashBoom, Cheer |
| 회피와 관중 반응 | Cape, Cheer |
| 철제 펜스, 벽 충돌, 벽돌 붕괴 | Fence, Wall, Debris |
| 마지막 돌진과 패배 | Snort, Strike, Fall, Cape, Defeat |
| 승리 연출과 CLEAR | Hoof, Wall, Debris, Dash, Hit, Victory, Cheer |

## 효과음 원본과 라이선스

아래 음원은 모두 배포 페이지 또는 동봉된 라이선스에 [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)으로 표시되어 있습니다. Freesound에서 공개한 고음질 MP3 미리듣기 파일과 Kenney 팩의 OGG를 사용했습니다. 필요한 구간을 잘라 피치, 필터, 잔향, 음량을 조절하고 여러 소리를 겹쳐 44.1 kHz, 16비트 모노 PCM WAV로 저장했습니다.

| 제작자와 원본 | 사용한 부분 | 적용한 효과음 |
| --- | --- | --- |
| Camilo_Vargas13 · [Toro Corriendo](https://freesound.org/people/Camilo_Vargas13/sounds/429846/) | 2.19초, 3.387초, 3.977초부터 각각 한 걸음과 4.12초의 마찰음 | Hoof1~3, Brake |
| Camilo_Vargas13 · [Toro Soplando](https://freesound.org/people/Camilo_Vargas13/sounds/429837/) | 황소 콧김 | Snort, Dash |
| FoolBoyMedia · [Crowd Cheer](https://freesound.org/people/FoolBoyMedia/sounds/397434/) | 경기장 환호와 박수 | Cheer |
| Widds · [metal gate – rattle handle, swing, clang](https://freesound.org/people/Widds/sounds/330522/) | 걸쇠와 철문 마찰음 | GateOpen, Fence |
| newagesoup · [metal-gate-slam](https://freesound.org/people/newagesoup/sounds/335976/) | 철문 충돌과 울림 | GateOpen, Fence |
| florianreichelt · [quick woosh](https://freesound.org/people/florianreichelt/sounds/683101/) | 짧은 바람 소리 | Cape, Dash, Hit, Strike |
| iwanPlays · [Bricks/Stones/Rocks/Gravel Falling](https://freesound.org/people/iwanPlays/sounds/567249/) | 돌 부딪히는 소리와 잔해 | Brake, Wall, Debris, Fall |
| Kenney · [Impact Sounds](https://kenney.nl/assets/impact-sounds) | impactPlank_medium_001, impactSoft_heavy_000, impactWood_heavy_003, impactPunch_heavy_001, impactMetal_heavy_000, impactBell_heavy_001 | GateOpen, Hoof1~3, Hit, Wall, Fence, Strike, Fall |
| Kenney · [RPG Audio](https://kenney.nl/assets/rpg-audio) | cloth2, cloth3, cloth4 | Cape, Brake, Fall |
| Kenney · [Music Jingles](https://kenney.nl/assets/music-jingles) | jingles_SAX02, jingles_SAX01 | Victory, Defeat |
