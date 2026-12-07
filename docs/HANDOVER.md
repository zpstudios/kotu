# KOTU 현재 상태와 인수인계

## 현재 상태

- **공식 배포·지정 PC**: [v0.442.1](https://github.com/zpstudios/kotu/releases/tag/v0.442.1) 공개, 제품 `68e0e080e0f4ce2b09f1321259bf0aa6e3f6ae9e`. 새 build·release 각각 1,648시험 통과. 자산 상세 대조·PC 설치는 대기다. 설치본은 v0.442.0이며 아래는 이전 설치 검증이다. A446 Windows 기본 글꼴을 편집 본문까지 통일했다. 정확한 제품 커밋의 build·release가 전체 native 빌드와 각각 1,634시험을 통과했다. 태그·latest·본문·8자산·업데이트 피드를 검증했고, 이 PC에는 공개 해시를 확인한 공식 Setup으로 설치했다. 설치 검증 당시 정상 종료·재시작 뒤에도 Full 1,188파일이 일치했다.
- **설정·창의 관측 시점**: 설치 검증 때 PID4860의 43키는 수용한 설치 직전 기준과 비교해 확인 시각만 달랐고 실제/저장 1679×1010(1,1)이 유지됐다. 준비 정상 종료의 기하 세 키 저장과 DPI144→96·작업 영역 축소에 따른 화면 밖 영역은 [설치 근거·검수 한계](DEVICE-CHECKS.md#a446)를 따른다. 이후 12월 1일 읽기 전용 인수에서는 앱 프로세스가 없었고 43키 중 `window.maximized`만 false→true로 달라졌다. 원인은 미확정이며 현재 설정을 과거 값으로 되돌리지 않았다. Test 원본 28키와 시작 오류 로그 부재를 확인했다. 설치 성공 증거와 이후 관측을 구분하며 문서 점검을 새 앱 실행 검수로 세지 않는다.
- **현재 조사·검수 출력**: [A439 r22 근거](history/evidence-index.md#a439-interaction-current)는 ETW File 녹화를 앱보다 먼저 시작해 live PID와 process/thread Start·Stop을 보존했다. 75초 단일 tick·세션 일치·정지/구독 해제·저장을 확인했고 긴 High 10건은 ETL 시간 범위 안이다. 다만 알려진 손실 12,358건과 같은 QPC 상충 125그룹으로 timeline 전체가 tainted여서 기간 합계·독립 스택·인과는 미확정이다. 안정 구간 비재현과 go 전 F10 context menu/Escape·캡처를 구분한다. 측정 네 파일 보존·정확한 15파일 원복·정상 Test publish·28키 설정 복원을 마쳤고 공식 43키는 불변이다. 새 정상 UI는 실행하지 않았다. r18 비교 부적격·r19 실패·r20 저장값/getter/스택 한계와 이전 설치·보호 근거는 유지한다.
- **보호 백업**: 최신 교체 전 v0.441.1은 `artifacts/a446-font-restore/pre-update-backup/`의 1,189파일이다. 원본 전후·사본 독립 해시와 설치 직전 재검증을 통과했다. 이전 `artifacts/a446-review/pre-update-backup/`의 v0.441.0·원래 46키와 보충 43키, A445/A444 이하 보호본은 불변이다. [보호 자료 위치](history/evidence-index.md#protected-material)를 따른다.
- **작업 환경**: `C:/Users/tsusa/github/kotu`의 master를 유지한다. 사용자 `.codex/`는 작업·검사 입력에서 제외하며 추적하지 않는다. 공식 앱 업데이트·재시작과 별도 검수 앱의 상시 승인은 [공식 절차](development/official-release-and-install.md), 문서 정리는 [완료·인계 절차](development/maintenance-notes.md#document-lifecycle)를 따른다.

## 열린 작업과 다음 시작점

- **선택된 A447 수리·검수**: [텍스트 열기 조사](history/requirements-completed-index.md#a447)에서 printable ASCII+LF의 네이티브 선행 대입을 생략하는 [후보](features/editor/local-text-editor-A401.md#a447-candidate)를 구현했다. 로컬 1,648시험·정적 검토, 대표 a/c/e 각 3회와 12만 줄·ASCII·빈 파일·혼합 CRLF의 저장/Undo, 상한 보호·초기 실패 복구를 확인했다. 전후 분석은 선행 대입 생략을 확인했지만 최초 가시·사용 가능 시간의 개선율은 확정하지 않는다. 정상 종료·자산/설정 원복·공식 설정 불변을 확인했다. 독립 검토 후 제품을 commit·push·공개했다. 다음은 공식 자산 대조·보호 백업·이 PC 설치다. [근거·한계](history/evidence-index.md#a447-text-open)를 따른다. 20초 제보·p05 이상값 원인은 미확정이다. 화면 판독은 엇갈렸으나 Return·Save·Undo-save 원본의 중간 본문 픽셀은 동일했다.
- **A441 공개 직후 재확인**: v0.442.1 공개 약 26초 뒤 격리 조회와 정상 재시작한 공식 PID5776의 시작 조회·Updates 표시가 새 버전으로 일치했다. 다운로드·설치는 아직 하지 않았다. 정상 종료의 창 기하 다섯 키 변경은 보존했고 과거 값으로 되돌리지 않았다. 현재 설정을 새 백업 기준으로 삼는다. [근거·설정 차이](history/evidence-index.md#a441-update-check)를 따르며 과거 조회 차이의 [원인은 미확정](REQUIREMENTS.md#a441)이다.
- **A439 남은 조사**: [현재 관측·조건](features/shell/design-library-A427.md#a439-current-latency)과 `artifacts/a439-interaction-followup/checkpoint.json`을 따른다. 다음 고유 회차는 손실 없는 수집을 위해 기록 길이·프로필·버퍼와 앱/ETW 시작·종료 순서를 준비하고 독립 검토한다. r22 손실의 위치·원인을 File I/O나 버퍼로 단정하지 않는다. live PID·설정·관리자 recording, Test 100%·DPI192·최대화·가시 Archive와 F10 초점/context menu를 보존하고 조작/캡처 구간과 무간섭 구간을 구분한다. 실제 긴 High·손실·상충·자동 저장·수명·가시 경계·추적 포괄을 검증하며 비재현은 해결이 아니다. 수동 중단은 F10, F11은 금지다. 종료 후 측정 네 파일 보존·정확한 manifest 원복·정상 publish를 마친다. r15 taint·변환 경고·원시 수명/버전/독립 스택과 실제 DLL·태그 소스 차이의 한계는 유지한다.
- **A442 후속 조건**: 과거 [위치·DPI 차이](REQUIREMENTS.md#a442)의 최초 원인은 미해결이다. 이번 정상 저장·재시작 성공을 과거 인과 해결로 확대하지 않는다.
- **선택 밖 범위**: A438 HWP/PDF 검색은 현재 버전에도 포함된다. 실제 IME·고대비/DPI·암호/초대형/빠른 교체, A418 테스트판 동시 설치 중 웹 업데이트, 녹음·녹화 실제 검수와 A406/A407 보류를 [DEVICE-CHECKS](DEVICE-CHECKS.md)·[REQUIREMENTS](REQUIREMENTS.md#open-work)에 유지한다. 남은 결정과 확정 사양은 각각 요구사항과 [기능 정본](features/product-contracts.md)에서 관리한다.

이전 세션의 배포·관측·정정 근거는 [공유 근거 색인](history/evidence-index.md)에서 찾는다. 완료·인계 때 이 파일은 최신 상태와 바로 다음 행동으로 고쳐 쓴다.
