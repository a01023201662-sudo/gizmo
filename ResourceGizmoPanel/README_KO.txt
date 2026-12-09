Resource Gizmo Panel v0.1.2 — 마나/사이킥 표시 복구 시험판
대상: RimWorld 1.6 / 1.7, Harmony. 원본 모드 선택적 연동.

사용자 v0.1.1 로그: 내공/수위/영혼/혈액정수 1/1, 마나/사이킥 0/0, mana textures=True.
독립 패널 작동 확인. 0/0은 원본 출력 및 직접 공급자 반환 단계에서 누락된 상태.
마나: 원본 CompManaCore의 ShowsSpells 조건이 주문/시전 가능 주문을 검사하는 사실 확인.
기존 CompManaCore.mage가 true이고 실제 CompManaCast가 있을 때 원본 Gizmo_ManaBar를 만들어 comp를 연결. 실제 마나 계산 및 저장 변경 없음. CompManaCast별 캐시로 기즈모 상태 유지.
사이킥: ManaOdyssey의 Patch_PsyfocusBarWithoutPsycast가 NeedToShowGizmo 결과를 false로 만들 수 있음. 원본 조건이 false라도 실제 psylink/사이킥 능력/신경열이 존재하고 감응력이 있으면 원본 tracker.GetGizmo() 호출. 사이킥 부여 없음. 원본 전역 패치 수정 없음.
두 항목 모두 기존 원본 기즈모 우선. 원본 4개와 패널 배치는 v0.1.1 유지.

설치: Source/ 및 ResourceGizmoPanel/About/About.xml을 교체. 기존 References/ 유지 가능.
.github/workflows/main.yml을 동봉 build.yml 내용으로 교체 또는 build.yml만 사용.
Actions 실행, ResourceGizmoPanel_v0_1_2_Mod 아티팩트 다운로드 후 내부 ZIP을 풀어 기존 모드 폴더 교체. 게임 완전 재시작.

진단: v0.1.2 제목 및 케레스 선택 후 진단 클릭. ResourceGizmoPanel 검색.
visible/received: 내공=1/1, 경지 수위=1/1, 마나=1/1, 영혼=1/1, 혈액정수=1/1, 사이킥=1/1 (조건 충족 시 기대치)
fallback=마나<direct CompManaCast,사이킥<direct PsychicEntropy (visibility override) 등.
mana(core=...,cast=...,rolled=...,mage=...); psy(need=...,link=...,sensitive=...,psycast=...,entropy=...)
0/0 지속 시 위 전체 진단 한 줄을 제공. 오류가 있다면 stacktrace 첫 줄/예외 유형과 메시지도 제공.
Log.Message 스택 프레임 자체는 오류의 증거가 아님.
정적 검사만 수행; 컴파일/실기 미검증.
