# KOTU 현재 상태와 인수인계

## 현재 상태

- **공식 배포·지정 PC**: [v0.442.1](https://github.com/zpstudios/kotu/releases/tag/v0.442.1), 제품 `68e0e080e0f4ce2b09f1321259bf0aa6e3f6ae9e`를 이 PC에 공식 Setup으로 설치했다. 제품 build·release 각각 1,648시험, 태그·latest·본문·8자산·피드와 다운로드 해시를 확인했다. 설치 후 정상 종료·재시작 뒤에도 공개 Full 1,188파일·두 설치 도우미 대응 경로가 일치했다. [공식 설치 근거](history/evidence-index.md#a447-text-open)를 따른다.
- **설정·창의 관측 시점**: A448·A449 후보 Test의 S1/S4 화면 검수를 마치고 순위 창을 연 상태에서 정상 종료했다. KOTU 프로세스 0·창 부재, 공식 43키 불변을 확인했으며 Test의 폴더·보기·열 설정 변화를 기록한 뒤 28키 원문 해시로 복원했다. [현재 관측·복원 근거](history/evidence-index.md#a448-folder-sizes)를 따른다. [p07의 공식 앱 실행·Test 위치 변화](https://github.com/zpstudios/kotu/blob/bc8e2a4d1ad2eb3c74f900715965abea913b0b4d/docs/history/evidence-index.md#L9)와 [설치 직후 기하·재시작](https://github.com/zpstudios/kotu/blob/aff4a1d58f9916b099c2e0b106ab43306c887129/docs/HANDOVER.md#L6)은 과거 관측이며 원인 해결로 확대하지 않는다.
- **현재 조사·검수 출력**: [A439 r22 근거](history/evidence-index.md#a439-interaction-current)는 ETW File 녹화를 앱보다 먼저 시작해 live PID와 process/thread Start·Stop을 보존했다. 75초 단일 tick·세션 일치·정지/구독 해제·저장을 확인했고 긴 High 10건은 ETL 시간 범위 안이다. 다만 알려진 손실 12,358건과 같은 QPC 상충 125그룹으로 timeline 전체가 tainted여서 기간 합계·독립 스택·인과는 미확정이다. 안정 구간 비재현과 go 전 F10 context menu/Escape·캡처를 구분한다. 측정 네 파일 보존·정확한 15파일 원복·정상 Test publish·28키 설정 복원을 마쳤고 공식 43키는 불변이다. 새 정상 UI는 실행하지 않았다. r18 비교 부적격·r19 실패·r20 저장값/getter/스택 한계와 이전 설치·보호 근거는 유지한다.
- **보호 백업**: 교체 전 v0.442.0 설치·설정은 `artifacts/a447-text-open/pre-update-backup/`의 1,371파일로 보존했다. 원본 전후·사본 독립 해시와 재개 후 설치 직전 재대조를 통과했다. 이전 v0.441.1의 A446 보호본과 그 이전 백업은 덮거나 재생성하지 않았다. [구성·보호 자료 위치](history/evidence-index.md#protected-material)를 따른다.
- **작업 환경**: `C:/Users/tsusa/github/kotu`의 master를 유지한다. 사용자 `.codex/`는 작업·검사 입력에서 제외하며 추적하지 않는다. 공식 앱 업데이트·재시작과 별도 검수 앱의 상시 승인은 [공식 절차](development/official-release-and-install.md), 문서 정리는 [완료·인계 절차](development/maintenance-notes.md#document-lifecycle)를 따른다.

## 열린 작업과 다음 시작점

- **선택된 A448·A449 검수**: [혼합 Top 10·List 폴더 합계](features/explorer/folder-size-A448-A449.md)의 v0.442.2 후보는 전체 1,668시험·일반/Standalone 빌드·독립 검토와 [S1/S4 화면 검수](DEVICE-CHECKS.md#a448)를 통과했다. 다음은 건별 커밋·즉시 push·공식 배포와 새 보호 백업 후 설치다. [중요도 기준](development/release-notes-workflow.md#version-policy)에 따라 작은 편의 기능의 patch로 독립 검토했다. A447 p08의 완료·복원과 최초 가시/입력 시각·제보 원인의 [미확정 조사](REQUIREMENTS.md#a447)는 보존한다.
- **A441 공개 직후 재확인**: v0.442.1 공개 약 26초 뒤 격리 조회와 정상 재시작한 공식 앱의 조회·Updates 표시가 새 버전으로 일치했다. 당시 정상 종료의 기하 다섯 키 변경을 보존하고 현재 값을 설치 백업 기준으로 삼았다. 이후 공식 Setup 설치는 Updates 버튼의 다운로드·설치 검수와 구분한다. [근거·설정 차이](history/evidence-index.md#a441-update-check)를 따르며 과거 조회 차이의 [원인은 미확정](REQUIREMENTS.md#a441)이다.
- **A439 남은 조사**: [현재 관측·조건](features/shell/design-library-A427.md#a439-current-latency)과 `artifacts/a439-interaction-followup/checkpoint.json`을 따른다. 다음 고유 회차는 손실 없는 수집을 위해 기록 길이·프로필·버퍼와 앱/ETW 시작·종료 순서를 준비하고 독립 검토한다. r22 손실의 위치·원인을 File I/O나 버퍼로 단정하지 않는다. live PID·설정·관리자 recording, Test 100%·DPI192·최대화·가시 Archive와 F10 초점/context menu를 보존하고 조작/캡처 구간과 무간섭 구간을 구분한다. 실제 긴 High·손실·상충·자동 저장·수명·가시 경계·추적 포괄을 검증하며 비재현은 해결이 아니다. 수동 중단은 F10, F11은 금지다. 종료 후 측정 네 파일 보존·정확한 manifest 원복·정상 publish를 마친다. r15 taint·변환 경고·원시 수명/버전/독립 스택과 실제 DLL·태그 소스 차이의 한계는 유지한다.
- **A442 후속 조건**: 과거 [위치·DPI 차이](REQUIREMENTS.md#a442)의 최초 원인은 미해결이다. 이번 정상 저장·재시작 성공을 과거 인과 해결로 확대하지 않는다.
- **선택 밖 범위**: A438 HWP/PDF 검색은 현재 버전에도 포함된다. 실제 IME·고대비/DPI·암호/초대형/빠른 교체, A418 테스트판 동시 설치 중 웹 업데이트, 녹음·녹화 실제 검수와 A406/A407 보류를 [DEVICE-CHECKS](DEVICE-CHECKS.md)·[REQUIREMENTS](REQUIREMENTS.md#open-work)에 유지한다. 남은 결정과 확정 사양은 각각 요구사항과 [기능 정본](features/product-contracts.md)에서 관리한다.

이전 세션의 배포·관측·정정 근거는 [공유 근거 색인](history/evidence-index.md)에서 찾는다. 완료·인계 때 이 파일은 최신 상태와 바로 다음 행동으로 고쳐 쓴다.
