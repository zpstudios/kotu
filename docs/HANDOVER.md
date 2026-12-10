# KOTU 현재 상태와 인수인계

## 현재 상태

- **공식 배포·지정 PC**: [v0.442.3](https://github.com/zpstudios/kotu/releases/tag/v0.442.3), 제품 `77a227e9941500fe88c83e7497889af875c66ff4`의 A450 배율 수정·공식 Setup 설치·정상 재시작을 완료했다. build·release 각각 1,691시험, 공개 자산·피드·해시, 실제 화면과 두 번째 시작, Full 1,188파일·두 설치 도우미 대응 경로와 시작 오류 로그 부재를 확인했다. [설치·재시작 근거](history/evidence-index.md#a450-ui-scale)를 따른다.
- **설정·창의 관측 시점**: A450 Test 검수 후 28키 원문과 합성 TXT 해시를 복원·확인했다. 공식 업데이트 전 정상 종료가 저장한 창 크기·위치 네 값은 새 백업 기준으로 보존했다. 설치 후 Settings 200%·현재/최신 v0.442.3과 시작 메뉴를 확인했으며 정상 종료 때 43키 변화는 없었다. 두 번째 실행 PID4452의 Hardware 화면·설치 대조를 통과했고 설치 직전 대비 업데이트 확인 시각만 바뀌었다. [A448의 이전 기하·패널 관측](history/evidence-index.md#a448-folder-sizes)과 A442 과거 원인은 구분한다.
- **현재 조사·검수 출력**: [A439 r22 근거](history/evidence-index.md#a439-interaction-current)는 ETW File 녹화를 앱보다 먼저 시작해 live PID와 process/thread Start·Stop을 보존했다. 75초 단일 tick·세션 일치·정지/구독 해제·저장을 확인했고 긴 High 10건은 ETL 시간 범위 안이다. 다만 알려진 손실 12,358건과 같은 QPC 상충 125그룹으로 timeline 전체가 tainted여서 기간 합계·독립 스택·인과는 미확정이다. 안정 구간 비재현과 go 전 F10 context menu/Escape·캡처를 구분한다. 측정 네 파일 보존·정확한 15파일 원복·정상 Test publish·28키 설정 복원을 마쳤고 공식 43키는 불변이다. 새 정상 UI는 실행하지 않았다. r18 비교 부적격·r19 실패·r20 저장값/getter/스택 한계와 이전 설치·보호 근거는 유지한다.
- **보호 백업**: 교체 전 v0.442.2 설치·설정은 `artifacts/a450-ui-scale/pre-update-backup/`의 1,189파일로 보존했다. 원본 전후·사본 독립 해시와 설치 직전 재대조를 통과했다. A448의 1,189파일·A447의 1,371파일 및 그 이전 보호본은 덮거나 재생성하지 않았고 보호 메타데이터 12개가 유지됐다. [구성·보호 자료 위치](history/evidence-index.md#protected-material)를 따른다.
- **작업 환경**: `C:/Users/tsusa/github/kotu`의 master를 유지한다. 사용자 `.codex/`는 작업·검사 입력에서 제외하며 추적하지 않는다. 공식 앱 업데이트·재시작과 별도 검수 앱의 상시 승인은 [공식 절차](development/official-release-and-install.md), 문서 정리는 [완료·인계 절차](development/maintenance-notes.md#document-lifecycle)를 따른다.

## 열린 작업과 다음 시작점

- **선택된 작업 완료**: [A450](history/requirements-completed-index.md#a450)은 로컬 검증부터 공식 배포·설치·정상 재시작까지 완료했으며 다음 제품 작업은 선택되지 않았다. 실제 모니터 DPI 이동은 [미관측 검수 범위](DEVICE-CHECKS.md#a450)로 남긴다. A447의 [미확정 조사](REQUIREMENTS.md#a447)는 유지한다.
- **A441 공개 직후 재확인**: v0.442.1 공개 약 26초 뒤 격리 조회와 정상 재시작한 공식 앱의 조회·Updates 표시가 새 버전으로 일치했다. 당시 정상 종료의 기하 다섯 키 변경을 보존하고 현재 값을 설치 백업 기준으로 삼았다. 이후 공식 Setup 설치는 Updates 버튼의 다운로드·설치 검수와 구분한다. [근거·설정 차이](history/evidence-index.md#a441-update-check)를 따르며 과거 조회 차이의 [원인은 미확정](REQUIREMENTS.md#a441)이다.
- **A439 남은 조사**: [현재 관측·조건](features/shell/design-library-A427.md#a439-current-latency)과 `artifacts/a439-interaction-followup/checkpoint.json`을 따른다. 다음 고유 회차는 손실 없는 수집을 위해 기록 길이·프로필·버퍼와 앱/ETW 시작·종료 순서를 준비하고 독립 검토한다. r22 손실의 위치·원인을 File I/O나 버퍼로 단정하지 않는다. live PID·설정·관리자 recording, Test 100%·DPI192·최대화·가시 Archive와 F10 초점/context menu를 보존하고 조작/캡처 구간과 무간섭 구간을 구분한다. 실제 긴 High·손실·상충·자동 저장·수명·가시 경계·추적 포괄을 검증하며 비재현은 해결이 아니다. 수동 중단은 F10, F11은 금지다. 종료 후 측정 네 파일 보존·정확한 manifest 원복·정상 publish를 마친다. r15 taint·변환 경고·원시 수명/버전/독립 스택과 실제 DLL·태그 소스 차이의 한계는 유지한다.
- **A442 후속 조건**: 과거 [위치·DPI 차이](REQUIREMENTS.md#a442)의 최초 원인은 미해결이다. v0.442.1 정상 저장·재시작 성공을 과거 인과 해결로 확대하지 않는다.
- **선택 밖 범위**: A438 HWP/PDF 검색은 현재 버전에도 포함된다. 실제 IME·고대비/DPI·암호/초대형/빠른 교체, A418 테스트판 동시 설치 중 웹 업데이트, 녹음·녹화 실제 검수와 A406/A407 보류를 [DEVICE-CHECKS](DEVICE-CHECKS.md)·[REQUIREMENTS](REQUIREMENTS.md#open-work)에 유지한다. 남은 결정과 확정 사양은 각각 요구사항과 [기능 정본](features/product-contracts.md)에서 관리한다.

이전 세션의 배포·관측·정정 근거는 [공유 근거 색인](history/evidence-index.md)에서 찾는다. 완료·인계 때 이 파일은 최신 상태와 바로 다음 행동으로 고쳐 쓴다.
