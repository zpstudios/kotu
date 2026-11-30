# KOTU 현재 상태와 인수인계

## 현재 상태

- **공식 제품·지정 PC**: v0.441.0, 제품 커밋 `3f4df98e3e5359c2f6ecc84915f3205d07c3df66`. [공식 릴리스](https://github.com/zpstudios/kotu/releases/tag/v0.441.0). A445 기본 꺼짐 Details 열을 minor로 배포·설치했다. 정확한 제품 커밋의 build·release는 전체 native 빌드와 각각 1,634시험을 포함해 성공했다. 공개 latest·8자산과 공식 Full의 설치 파일 1,188개를 대조했다.
- **설치·창 배치 판정**: A445 설치 당시 공식 업데이터의 다운로드·설치/재시작 뒤, 별도의 정상 종료와 다음 재시작까지 확인했다. 설정 43키와 실제·저장 2238×1346·위치 1,1·DPI192를 유지하며 업데이트 확인 시각만 달라졌다. 교체 전 v0.440.0 정상 종료는 이미 관측된 실제 크기로 너비·높이 두 키를 저장했다. 원래 1438×1128 설정은 새 백업에 보존하며 이 변화를 설정 불변으로 세지 않는다. 임시 시작 오류 로그는 없고 기존 995바이트 보호 복사본은 불변이다. 과거 DPI·실제/저장 차이의 최초 원인은 미확정이다.
- **현재 근거**: `artifacts/a445-review/final-validation.json`이 로컬 검수·공식 CI·공개 파일·설치·후속 종료/재시작을 연결한다. `checkpoint.json`은 최종 문서 커밋·CI 상태를, `pre-install-v0.441.0.json`은 원본과 정상 종료 후 허용한 기하를 구분한다. 고유 관측·실패·보호 경로와 이전 A444 이하 결과는 [공유 근거 색인](history/evidence-index.md)에서 회수한다.
- **보호 백업**: 최신은 교체 전 v0.440.0의 `artifacts/a445-review/pre-update-backup/`다. 원본 전후·사본 전체 해시와 독립 재해시를 통과했다. 상위 설정·로그 기준과 설치 검증도 보호한다. 이전 A444 v0.439.1 이하 보호본은 불변이다. [보호 자료 위치](history/evidence-index.md#protected-material)를 따른다. 비교 빌드 임시 3경로는 2026-11-30 사용자의 개별 삭제 승인으로 정리했고 주요 보호 근거의 해시 불변을 확인했다. 기존 자동 승인 거절과 후속 삭제 결과는 checkpoint의 `MaterialRetentionReason`·`MaterialCleanup`으로 구분한다.
- **작업 환경**: `C:/Users/tsusa/github/kotu`의 master를 유지한다. 사용자 `.codex/`는 작업·검사 입력에서 제외하며 추적하지 않는다. 공식 앱 업데이트·재시작과 별도 검수 앱의 상시 승인은 [공식 절차](development/official-release-and-install.md), 문서 정리는 [완료·인계 절차](development/maintenance-notes.md#document-lifecycle)를 따른다.

## 열린 작업과 다음 시작점

- **선택 작업 진행**: [A439](REQUIREMENTS.md#a439)의 트리 초기 캐시 수리를 v0.441.1 제품 소스에 반영했다. 로컬 1,634시험·20프로젝트 구조 검사·Standalone·무진단 publish와 메뉴/전환·트리 키보드/폴더/스크롤·앱 100/125%·창 최대화/복귀를 검수했다. 정상 종료·Test 원본 복원·공식 46키 보존을 확인했다. 다음은 정확한 제품 커밋의 공식 전체 native CI·공개 자산 검증, 새 v0.441.0 백업, 공식 설치와 정상 종료/재시작이다. 현재 공식창은 최소화돼 설치 전 새 작업 영역과 실제 표시 기하를 다시 대조한다. [A446 글꼴](features/shell/design-library-A427.md#a446)의 더 이전 Windows 기본 글꼴 질문은 미응답이므로 유지한다. `artifacts/a446-review/checkpoint.json`과 [근거 색인](history/evidence-index.md)에서 재개한다.
- **A442 후속 조건**: [이전 위치·DPI 차이](REQUIREMENTS.md#a442)의 발생 시점·원인은 여전히 미확정이다. A444 교체 전 네 키, A445 교체 전 너비·높이 두 키의 정상 종료 저장은 각각 이미 관측된 실제 배치와 일치했다. 이전 수리·복원·재시작 성공과 함께 [근거 색인](history/evidence-index.md)에 보존한다. 추가 재현 시 조작·배율·실제 창과 저장값·종료 순서를 대조한다. Snap·연속 프레임 등 미관측 조건은 [검수 기록](DEVICE-CHECKS.md#a442)에 유지한다.
- **A439 남은 한계**: v0.437.0 수리의 공식 배포·설치와 이번 로컬 v0.441.1 검수를 구분한다. 제품 적용 뒤에도 100ms 초과 대기와 첫 Archive 전환을 걸친 Low 대기 한 건이 남았다. [기존 첫 WinUI 종료](REQUIREMENTS.md#a439)는 추가 재현 시 조작·WER/덤프로 조사하며 후속 비재현을 해결로 세지 않는다. 단회 결과를 전체 입력 지연 해결·회귀 배수·GC 제거·스킨 인과로 확대하지 않는다. [미관측 검수 범위](DEVICE-CHECKS.md#a439)는 유지한다.
- **A438 HWP·PDF 검색**: 구현·공식 배포·설치를 완료했고 현재 버전에도 포함된다. 인덱싱/검색 대기 중 휠·Ctrl+휠, pending/error 팝업·실제 IME·고대비/DPI·암호/초대형/빠른 교체의 미관측 조건은 [DEVICE-CHECKS](DEVICE-CHECKS.md#a438)에 유지한다. 과거 A438/A439/A444/A445의 미커밋 manifest는 당시 해시 근거이며 현재 미커밋 상태가 아니다.
- **선택 밖 범위**: 남은 개발·조사·결정은 [REQUIREMENTS](REQUIREMENTS.md#open-work), 검수 경계는 [DEVICE-CHECKS](DEVICE-CHECKS.md), 확정 사양은 [기능 정본](features/product-contracts.md)에서 관리한다. A418의 테스트판 동시 설치 중 웹 업데이트는 일반 정식 업데이트 성공과 구분한 미관측 범위다. 녹음·녹화 실제 검증과 A406/A407 보류는 유지한다. 새 백로그 항목은 별도 선택 없이 시작하지 않는다.

이전 세션의 배포·관측·정정 근거는 [공유 근거 색인](history/evidence-index.md)에서 찾는다. 완료·인계 때 이 파일은 최신 상태와 바로 다음 행동으로 고쳐 쓴다.
