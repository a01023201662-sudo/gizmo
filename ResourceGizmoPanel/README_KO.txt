Resource Gizmo Panel v0.1.3 — 사이킥 게이지 직접 복구 시험판
대상: RimWorld 1.6 / 1.7, Harmony. 원본 모드 선택 연동.

v0.1.2 실기: 내공/수위/마나/영혼/혈액정수 정상. 패널 이동/접기, 혈액정수 목표량 정상. 사이킥만 0/0.
사용자 로그: psy(need=False,link=True,sensitive=True,psycast=False,entropy=False).
바닐라 1.6/1.7의 PsychicEntropyGizmo(Pawn_PsychicEntropyTracker) 공개 생성자 확인.
기존 GetGizmo() 반환은 다른 모드 패치에 영향받을 수 있고 v0.1.2에서는 AddMissing 및 패널 목록이 Visible 검사를 재수행함. 실제 탈락 단계는 미확정.
실제 트래커에 연결된 원본 PsychicEntropyGizmo를 직접 생성, 트래커별 패널 전용 캐시에 보관. 정상 원본 게이지는 우선 사용. 기존 표시 자격 조건 유지. 패널 전용 인스턴스만 Visible 검사 우회. 원본 트래커의 gizmo 캐시 및 전역 Harmony 패치를 변경하지 않음. 초집중 목표치 변경은 원본 GizmoOnGUI의 SetPsyfocusTarget 사용.
기존 5종 수집/렌더링 및 레이아웃 유지. 기존 설정 저장 키 유지.

설치: Source/, ResourceGizmoPanel/ 교체. References/ 유지 가능. 기존 .github/workflows/main.yml을 이번 main.yml로 교체. 이전 build.yml이 존재하면 삭제해 중복 빌드를 방지. Actions 빌드 후 ResourceGizmoPanel_v0_1_3_Mod 내부 ZIP 풀어서 기존 모드 폴더 교체, 게임 완전 재시작.

확인: 제목 v0.1.3, 사이킥 표시, 초집중 목표량 드래그, 재선택 후 목표량 유지, 사이킥 없는 림에서 미표시, 기존 5개 자원과 기술 정상.
진단 버튼: psyCached=...; psyNative(type=RimWorld.PsychicEntropyGizmo,rawVisible=...,panelVisible=True); forcedPsychic=True.
visible/received는 패널의 유효 표시 조건/수집 수를 기록. rawVisible은 원본 Visible 결과.
사이킥=1/1인데 그려지지 않는 경우 Native draw failed 또는 기타 오류의 첫 줄을 제공. 원본 GizmoOnGUI 자체가 타 모드에 의해 변경되었는지는 실기 검증 필요.
컴파일 및 게임 실행 미수행. 정적 검사만 수행.
