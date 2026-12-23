# KOTU 현재 상태와 인수인계

## 현재 상태

- **공식 배포·지정 PC**에 [v0.442.15](https://github.com/zpstudios/kotu/releases/tag/v0.442.15) 제품 `eb9afda3d597d2e5b8249255535956d3a2859e40`을 설치하고 실행했다. A447에서 창 복귀 후 검색란의 첫 Backspace가 빠지는 문제를 수정했다. 공식 build·release 각각 1,831시험, 공개 패키지·피드·설치 파일 1,188개와 도우미 두 경로를 대조했다. [검증 근거](history/evidence-index.md#a447-search-return)를 따른다.
- **설정과 검수 범위**를 구분한다. 정식 앱을 다시 실행해 하드웨어 화면을 확인했다. 종료 직후와 비교해 재실행 후 설정 52개 중 업데이트 확인 시각만 바뀌었다. [A455](history/evidence-index.md#a455-folder-display)의 과거 OneDrive 부분 합계에서 개별 누락 항목은 알 수 없다. 이전 [A450 배율](history/evidence-index.md#a450-ui-scale)과 [A448 기하·패널](history/evidence-index.md#a448-folder-sizes) 관측을 A442 과거 원인 해결로 확대하지 않는다.
- **보류 중인 계측** [A439 r23](history/evidence-index.md#a439-interaction-r23)은 수집 전 취소 오류로 중단했고 검수 앱과 설정을 복원했다. [r22 실측](features/shell/design-library-A427.md#a439-current-latency)의 긴 High 10건·손실 12,358·상충 125그룹과 스택 한계는 유지한다.
- **보호 백업**으로 교체 전 v0.442.14 설치·설정 1,189파일을 `artifacts/a447-search-return/pre-update-backup/`에 보존했다. 원본 전후·사본 해시와 설치 직전 재대조를 통과했다. 이전 보호 메타데이터 34개를 대조했다. [구성·보호 자료 위치](history/evidence-index.md#protected-material)를 따른다.
- **작업 환경**: `C:/Users/tsusa/github/kotu`의 master를 유지한다. 사용자 `.codex/`는 작업·검사 입력에서 제외하며 추적하지 않는다. 공식 앱 업데이트·재시작과 별도 검수 앱의 상시 승인은 [공식 절차](development/official-release-and-install.md), 문서 정리는 [완료·인계 절차](development/maintenance-notes.md#document-lifecycle)를 따른다.

## 열린 작업과 다음 시작점

- **[A447 편집기](REQUIREMENTS.md#a447)와 [A380 전환](REQUIREMENTS.md#a380)**을 순서대로 선택했다. [한글 첫 실행](history/evidence-index.md#a447-input-probe)과 [오디오 해제·ZIP 오류](history/evidence-index.md#a380-switch-probe)를 조사했다. 잠금 해제 후 본문 클릭 전 Enter·실행 취소, 다중 창에서 F11과 Open file을 거친 손상 ZIP 오류 처리 2회를 확인하고 검수판 파일과 설정을 복원했다. v0.442.15에서 복귀와 함께 보낸 첫 Backspace가 두 번 누락됐다. v0.442.16 후보는 검색란의 복귀 직후 초점 손실에 대응한다. 기본 설정에서 끝·중간 커서 검수를 통과했고 공식 배포·설치와 실제 한글 조합 검수는 남았다. 최초 실행 20초 제보와 과거 종료의 원인은 미확정이다.

- **작업 보류**: 12월 13일 사용자가 원격 데스크톱 사용 중임을 알리고 [A439 조작 지연 조사](REQUIREMENTS.md#a439)를 보류했다. 재개 지시 전에는 수집하거나 관리자 승인을 다시 요청하지 않는다. 12월 12일 재시도도 취소 오류로 끝나 Test 실행 전 정상 파일과 설정을 복원했다. 승인창 표시 여부와 취소 원인은 미확정이다. 근거는 `artifacts/a439-interaction-followup/r23/resume-2/outcome.json`이다. A450 배포·설치는 완료됐으며 실제 모니터 DPI 이동은 [미관측 검수](DEVICE-CHECKS.md#a450)로 남긴다.
- **A441 공개 직후 재확인**: v0.442.1 공개 약 26초 뒤 격리 조회와 정상 재시작한 공식 앱의 조회·Updates 표시가 새 버전으로 일치했다. 당시 정상 종료의 기하 다섯 키 변경을 보존하고 현재 값을 설치 백업 기준으로 삼았다. 이후 공식 Setup 설치는 Updates 버튼의 다운로드·설치 검수와 구분한다. [근거·설정 차이](history/evidence-index.md#a441-update-check)를 따르며 과거 조회 차이의 [원인은 미확정](REQUIREMENTS.md#a441)이다. [A442 위치·DPI 차이](REQUIREMENTS.md#a442)의 최초 원인도 미해결이며 v0.442.1의 정상 저장·재시작 성공을 과거 인과 해결로 확대하지 않는다.
- **A439 재개 시**: 사용자 지시가 있으면 [현재 조건](features/shell/design-library-A427.md#a439-current-latency)과 `artifacts/a439-interaction-followup/checkpoint.json`을 따른다. r23 자료와 stage를 보존하고 현재 입력·준비 바이너리·고유 출력 조건을 재확인한다. 직접 승인 가능한 새 시도만 진행하고 실패 근거는 덮지 않는다. 실제 Windows 배율·DPI·기하를 관측하며 OS 설정은 바꾸지 않고 Test100%·최대화를 준비한다. ETW ready 뒤 새 Test 프로세스의 Hardware→Settings→Archive 첫/재방문과 live PID·F10 초점·조작/캡처 UTC 경계를 보존한다. 내부 QPC와 UTC를 임의 변환하지 않으며 늦은 go는 stable만 건너뛴다. 실제 긴 High·손실/상충·타이머·앱 수명·추적 포괄을 판정하고 CLR metadata 제외에 따른 스택 한계를 유지한다. 수동 중단은 F10, F11은 금지다. 종료 후 원형·설정·정상 출력 복원을 마치며 비재현이나 준비 성공을 해결로 세지 않는다.
- **선택 밖 범위**: A438 HWP/PDF 검색은 현재 버전에도 포함된다. 실제 IME·고대비/DPI·암호/초대형/빠른 교체, A418 테스트판 동시 설치 중 웹 업데이트, 녹음·녹화 실제 검수와 A406/A407 보류를 [DEVICE-CHECKS](DEVICE-CHECKS.md)·[REQUIREMENTS](REQUIREMENTS.md#open-work)에 유지한다. 남은 결정과 확정 사양은 각각 요구사항과 [기능 정본](features/product-contracts.md)에서 관리한다.

이전 세션의 배포·관측·정정 근거는 [공유 근거 색인](history/evidence-index.md)에서 찾는다. 완료·인계 때 이 파일은 최신 상태와 바로 다음 행동으로 고쳐 쓴다.
