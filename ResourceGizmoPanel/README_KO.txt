Resource Gizmo Panel v0.1.1 — 독립 맵 패널 시험판
대상: RimWorld 1.6 / 1.7, Harmony, 림무림 및 Mana Odyssey(선택).

변경점
v0.1.0은 DrawGizmoGridFor 범위 내부의 DrawGizmoGrid 패치에 패널 표시를 의존했습니다.
실기에서 패널 자체가 전혀 표시되지 않았으므로 이 경로 의존성을 제거했습니다.
v0.1.1은 바닐라 MapComponentOnGUI에서 직접 렌더링합니다. Harmony는 기존 기즈모 중복 제거에만 사용합니다.
Pawn.GetGizmos에서 자원을 우선 수집하고 누락 시 림무림 CompMartialArtist, Mana Odyssey CompManaCore/CompDeathMagic,
활성 혈액정수 유전자 및 사이킥 추적기의 원본 기즈모 반환 함수를 확인합니다. 원본 자원 표시 조건은 유지합니다.
게이지가 0개여도 선택된 림에 대해 패널 제목 및 진단 버튼을 표시합니다.
원본 숨김은 독립 패널이 같은 프레임에서 처리한 자원 종류만 대상으로 합니다.
타 UI가 바닐라 기즈모 경로 자체를 우회하면 중복이 남을 수 있습니다. 설정에서 원본 숨김을 끌 수 있습니다.

빌드 / 설치
1. 압축을 해제하고 GitHub 저장소의 Source/ 및 ResourceGizmoPanel/About/About.xml을 교체합니다.
   기존 References/는 그대로 사용 가능하며 새 빌드팩에도 포함됩니다.
2. 기존 .github/workflows/main.yml을 이 팩의 .github/workflows/build.yml 내용으로 교체합니다.
   또는 build.yml만 사용하고 main.yml은 삭제합니다. 두 워크플로를 함께 둘 필요는 없습니다.
   PC에서는 build_windows.cmd도 사용 가능합니다(.NET SDK 8 필요).
3. Actions > Build Resource Gizmo Panel > Run workflow. 성공 후 ResourceGizmoPanel_v0_1_1_Mod 아티팩트 다운로드.
4. 아티팩트의 안쪽 Mod.zip을 풀고 ResourceGizmoPanel 폴더를 Mods에 넣습니다.
   이전 v0.1.0 폴더를 삭제/교체합니다. About/과 Assemblies/YJ.ResourceGizmoPanel.dll이 같은 모드 루트에 있어야 합니다.
5. 활성화한 후 게임을 완전히 재시작합니다. 가급적 UI 모드 뒤에 배치합니다. 세이브를 백업합니다.

첫 확인: 모드 설정에 '자원 기즈모 패널'이 표시되는지, 설정 화면에 v0.1.1이 표시되는지.
자원 게이지 분리가 켜져 있는지, 패널 위치 초기화 버튼을 누르고 림을 선택했을 때 화면 상단 쪽에 '자원 v0.1.1' 제목이 표시되는지.

로그 (개발자 로그 또는 Player.log에서 ResourceGizmoPanel 검색)
- v0.1.1 DLL loaded; enabled=True : Mod 생성 성공
- v0.1.1 MapComponent created. : 맵 컴포넌트 생성 성공
- v0.1.1 independent GUI reached. : 독립 GUI 진입 성공
- v0.1.1 optional duplicate filter installed. : 선택적 중복 제거 패치 설치 성공
- v0.1.1 vanilla grid reached. : 바닐라 그리드 진입 성공
- visible/received: ... : 게이지별 표시 가능 개수/수집 개수 (직접 공급자 복구 포함)
- pawn resource gizmos=...; fallback=... : Pawn.GetGizmos 초기 수집 개수 및 직접 공급자 복구 항목/예외
- mana textures=... : 마나 게이지의 원본 텍스처 준비 여부
- Independent panel error / Native draw failed : 전체 예외 내용 확인

오류 발생 시 위 키워드가 포함된 로그와 모드 설정 표시 여부를 공유해 주세요.
컴파일 및 실제 게임 실행은 아직 검증하지 못했습니다. 바이너리 메타데이터와 IL, XML 및 ZIP 정적 검사만 수행했습니다.
