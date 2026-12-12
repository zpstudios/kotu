# KOTU 현재 상태와 인수인계

## 현재 상태

- **공식 배포·지정 PC**: [v0.442.3](https://github.com/zpstudios/kotu/releases/tag/v0.442.3), 제품 `77a227e9941500fe88c83e7497889af875c66ff4`의 A450 배율 수정·공식 Setup 설치·정상 재시작을 완료했다. build·release 각각 1,691시험, 공개 자산·피드·해시, 실제 화면과 두 번째 시작, Full 1,188파일·두 설치 도우미 대응 경로와 시작 오류 로그 부재를 확인했다. [설치·재시작 근거](history/evidence-index.md#a450-ui-scale)를 따른다.
- **설정·창의 관측 시점**: A450 Test 검수 후 28키 원문과 합성 TXT 해시를 복원·확인했다. 공식 업데이트 전 정상 종료가 저장한 창 크기·위치 네 값은 새 백업 기준으로 보존했다. 설치 후 Settings 200%·현재/최신 v0.442.3과 시작 메뉴를 확인했으며 정상 종료 때 43키 변화는 없었다. 두 번째 실행 PID4452의 Hardware 화면·설치 대조를 통과했고 설치 직전 대비 업데이트 확인 시각만 바뀌었다. [A448의 이전 기하·패널 관측](history/evidence-index.md#a448-folder-sizes)과 A442 과거 원인은 구분한다.
- **현재 조사·검수 출력**: [A439 r23](history/evidence-index.md#a439-interaction-r23)은 계측 준비·59순수시험·독립 검토와 Test100%·최대화 준비 뒤 관리자 요청 취소 오류로 수집 전에 멈췄다. 취소 원인·주체는 미확정이며 ETW·probe·새 지연 측정은 0이다. 준비 DLL/PDB 네 파일 보존·정확15파일 원복·정상 Test publish와 진단 부재, Test28키 원문 복원·이번 공식43키 불변을 확인했다. 943입력 대조는 문서 갱신 전 빌드·복원 시점이며 새 정상 UI는 실행하지 않았다. [r22 실측](features/shell/design-library-A427.md#a439-current-latency)의 긴 High10건·손실12,358·상충125그룹과 이전 실패·복원·스택 한계는 유지한다.
- **보호 백업**: 교체 전 v0.442.2 설치·설정은 `artifacts/a450-ui-scale/pre-update-backup/`의 1,189파일로 보존했다. 원본 전후·사본 독립 해시와 설치 직전 재대조를 통과했다. A448의 1,189파일·A447의 1,371파일 및 그 이전 보호본은 덮거나 재생성하지 않았고 보호 메타데이터 12개가 유지됐다. [구성·보호 자료 위치](history/evidence-index.md#protected-material)를 따른다.
- **작업 환경**: `C:/Users/tsusa/github/kotu`의 master를 유지한다. 사용자 `.codex/`는 작업·검사 입력에서 제외하며 추적하지 않는다. 공식 앱 업데이트·재시작과 별도 검수 앱의 상시 승인은 [공식 절차](development/official-release-and-install.md), 문서 정리는 [완료·인계 절차](development/maintenance-notes.md#document-lifecycle)를 따른다.

## 열린 작업과 다음 시작점

- **작업 보류**: 12월 13일 사용자가 원격 데스크톱 사용 중임을 알리고 [A439 조작 지연 조사](REQUIREMENTS.md#a439)를 보류했다. 재개 지시 전에는 수집하거나 관리자 승인을 다시 요청하지 않는다. 12월 12일 재시도도 취소 오류로 끝나 Test 실행 전 정상 파일과 설정을 복원했다. 승인창 표시 여부와 취소 원인은 미확정이다. 근거는 `artifacts/a439-interaction-followup/r23/resume-2/outcome.json`이다. A450 배포·설치는 완료됐으며 실제 모니터 DPI 이동은 [미관측 검수](DEVICE-CHECKS.md#a450), A447은 [미확정 조사](REQUIREMENTS.md#a447)로 남긴다.
- **A441 공개 직후 재확인**: v0.442.1 공개 약 26초 뒤 격리 조회와 정상 재시작한 공식 앱의 조회·Updates 표시가 새 버전으로 일치했다. 당시 정상 종료의 기하 다섯 키 변경을 보존하고 현재 값을 설치 백업 기준으로 삼았다. 이후 공식 Setup 설치는 Updates 버튼의 다운로드·설치 검수와 구분한다. [근거·설정 차이](history/evidence-index.md#a441-update-check)를 따르며 과거 조회 차이의 [원인은 미확정](REQUIREMENTS.md#a441)이다.
- **A439 재개 시**: 사용자 지시가 있으면 [현재 조건](features/shell/design-library-A427.md#a439-current-latency)과 `artifacts/a439-interaction-followup/checkpoint.json`을 따른다. r23 자료와 stage를 보존하고 현재 입력·준비 바이너리·고유 출력 조건을 재확인한다. 직접 승인 가능한 새 시도만 진행하고 실패 근거는 덮지 않는다. 실제 Windows 배율·DPI·기하를 관측하며 OS 설정은 바꾸지 않고 Test100%·최대화를 준비한다. ETW ready 뒤 새 Test 프로세스의 Hardware→Settings→Archive 첫/재방문과 live PID·F10 초점·조작/캡처 UTC 경계를 보존한다. 내부 QPC와 UTC를 임의 변환하지 않으며 늦은 go는 stable만 건너뛴다. 실제 긴 High·손실/상충·타이머·앱 수명·추적 포괄을 판정하고 CLR metadata 제외에 따른 스택 한계를 유지한다. 수동 중단은 F10, F11은 금지다. 종료 후 원형·설정·정상 출력 복원을 마치며 비재현이나 준비 성공을 해결로 세지 않는다.
- **A442 후속 조건**: 과거 [위치·DPI 차이](REQUIREMENTS.md#a442)의 최초 원인은 미해결이다. v0.442.1 정상 저장·재시작 성공을 과거 인과 해결로 확대하지 않는다.
- **선택 밖 범위**: A438 HWP/PDF 검색은 현재 버전에도 포함된다. 실제 IME·고대비/DPI·암호/초대형/빠른 교체, A418 테스트판 동시 설치 중 웹 업데이트, 녹음·녹화 실제 검수와 A406/A407 보류를 [DEVICE-CHECKS](DEVICE-CHECKS.md)·[REQUIREMENTS](REQUIREMENTS.md#open-work)에 유지한다. 남은 결정과 확정 사양은 각각 요구사항과 [기능 정본](features/product-contracts.md)에서 관리한다.

이전 세션의 배포·관측·정정 근거는 [공유 근거 색인](history/evidence-index.md)에서 찾는다. 완료·인계 때 이 파일은 최신 상태와 바로 다음 행동으로 고쳐 쓴다.
