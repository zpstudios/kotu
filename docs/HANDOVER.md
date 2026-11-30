# KOTU 현재 상태와 인수인계

## 현재 상태

- **공식 배포**: v0.441.1, 제품 커밋 `90ea5e4078586ed880e1f9d7b1dced8b5697e9e1`. [공식 릴리스](https://github.com/zpstudios/kotu/releases/tag/v0.441.1). A439 초기 트리 캐시 수리를 patch로 배포했다. 정확한 제품 커밋의 build·release는 전체 native 빌드와 각각 1,634시험을 포함해 성공했다. 공개 태그·latest·본문·8자산·업데이트 피드와 공식 Full의 1,188파일을 검증했다. 이 PC 설치는 아직 남았다.
- **지정 PC·연결 대기**: 설치본은 v0.441.0·제품 `3f4df98e3e5359c2f6ecc84915f3205d07c3df66`이며 공식 PID4084·설정 46키와 Test 원본 28키를 보존했다. 공식 창 활성화 두 번이 `GetCursorPos` 접근 거부 `0x80070005`로 실패해 화면 연결 복구를 요청했다. 읽기 관측은 최소화 상태·DPI192·normal placement 2238×1346(1,1)이며 실제 표시 크기 검증이 아니다. 작업 영역은 앞선 5120×2064에서 2280×1316으로 달라졌다. Windows 설정은 조작하지 않았으며 재개 후 실제 창 기하를 다시 대조한다.
- **현재 근거**: `artifacts/a446-review/official-ci.json`·`official-release/verification.json`이 공식 배포를, `backup-coverage.json`·`official-ui-blocked-state.json`이 새 백업과 설치 전 중단을 연결한다. `checkpoint.json`은 실행권·현재 상태·다음 행동이다. 이전 A445 설치 성공·기하 저장 차이와 A444 이하의 고유 관측·실패·보호 경로는 [공유 근거 색인](history/evidence-index.md)에서 회수한다.
- **보호 백업**: 최신은 현재 v0.441.0의 `artifacts/a446-review/pre-update-backup/`다. 원본 전후·사본 전체 해시와 독립 재해시를 통과했고 상위 설정·로그 기준도 보호한다. 설치 재개 때 이 백업을 재검증하며 재생성하지 않는다. 이전 A445 v0.440.0·A444 v0.439.1 이하 보호본은 불변이다. [보호 자료 위치](history/evidence-index.md#protected-material)를 따른다. 사용자 승인으로 삭제한 A445 임시 3경로와 보호 근거 12개 해시 불변은 A445 checkpoint의 `MaterialCleanup`에 보존한다.
- **작업 환경**: `C:/Users/tsusa/github/kotu`의 master를 유지한다. 사용자 `.codex/`는 작업·검사 입력에서 제외하며 추적하지 않는다. 공식 앱 업데이트·재시작과 별도 검수 앱의 상시 승인은 [공식 절차](development/official-release-and-install.md), 문서 정리는 [완료·인계 절차](development/maintenance-notes.md#document-lifecycle)를 따른다.

## 열린 작업과 다음 시작점

- **선택 작업 재개**: [A439](REQUIREMENTS.md#a439)의 v0.441.1 로컬 검수·공식 배포·새 백업은 완료했다. 사용자의 실제 화면 연결 복구 후 공식 창을 새로 식별하고 열린 작업·실제 기하를 확인한다. 기존 백업과 설치 직전 상태를 재검증한 뒤 Settings → Updates로 설치하고 정상 종료/재시작까지 파일 해시·46키 설정·실제/저장 기하·오류 기록을 대조한다. 이미 통과한 로컬 검수를 이유 없이 반복하지 않는다. [A446 글꼴](features/shell/design-library-A427.md#a446)의 더 이전 Windows 기본 글꼴 질문은 미응답이므로 유지한다. `artifacts/a446-review/checkpoint.json`과 [근거 색인](history/evidence-index.md)에서 재개한다.
- **A442 후속 조건**: [이전 위치·DPI 차이](REQUIREMENTS.md#a442)의 발생 시점·원인은 여전히 미확정이다. A444 교체 전 네 키, A445 교체 전 너비·높이 두 키의 정상 종료 저장은 각각 이미 관측된 실제 배치와 일치했다. 이전 수리·복원·재시작 성공과 함께 [근거 색인](history/evidence-index.md)에 보존한다. 추가 재현 시 조작·배율·실제 창과 저장값·종료 순서를 대조한다. Snap·연속 프레임 등 미관측 조건은 [검수 기록](DEVICE-CHECKS.md#a442)에 유지한다.
- **A439 남은 한계**: v0.437.0 수리의 공식 설치와 이번 v0.441.1 로컬 검수·공식 배포를 구분한다. 제품 적용 뒤에도 100ms 초과 대기와 첫 Archive 전환을 걸친 Low 대기 한 건이 남았다. [기존 첫 WinUI 종료](REQUIREMENTS.md#a439)는 추가 재현 시 조작·WER/덤프로 조사하며 후속 비재현을 해결로 세지 않는다. 단회 결과를 전체 입력 지연 해결·회귀 배수·GC 제거·스킨 인과로 확대하지 않는다. [미관측 검수 범위](DEVICE-CHECKS.md#a439)는 유지한다.
- **A438 HWP·PDF 검색**: 구현·공식 배포·설치를 완료했고 현재 버전에도 포함된다. 인덱싱/검색 대기 중 휠·Ctrl+휠, pending/error 팝업·실제 IME·고대비/DPI·암호/초대형/빠른 교체의 미관측 조건은 [DEVICE-CHECKS](DEVICE-CHECKS.md#a438)에 유지한다. 과거 A438/A439/A444/A445의 미커밋 manifest는 당시 해시 근거이며 현재 미커밋 상태가 아니다.
- **선택 밖 범위**: 남은 개발·조사·결정은 [REQUIREMENTS](REQUIREMENTS.md#open-work), 검수 경계는 [DEVICE-CHECKS](DEVICE-CHECKS.md), 확정 사양은 [기능 정본](features/product-contracts.md)에서 관리한다. A418의 테스트판 동시 설치 중 웹 업데이트는 일반 정식 업데이트 성공과 구분한 미관측 범위다. 녹음·녹화 실제 검증과 A406/A407 보류는 유지한다. 새 백로그 항목은 별도 선택 없이 시작하지 않는다.

이전 세션의 배포·관측·정정 근거는 [공유 근거 색인](history/evidence-index.md)에서 찾는다. 완료·인계 때 이 파일은 최신 상태와 바로 다음 행동으로 고쳐 쓴다.
