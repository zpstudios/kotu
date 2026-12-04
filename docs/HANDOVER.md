# KOTU 현재 상태와 인수인계

## 현재 상태

- **공식 배포·지정 PC**: v0.442.0, 제품 커밋 `2eee4bf1ecbae0dafb3579767867be847381a5d7`. [공식 릴리스](https://github.com/zpstudios/kotu/releases/tag/v0.442.0). A446 Windows 기본 글꼴을 편집 본문까지 통일했다. 정확한 제품 커밋의 build·release가 전체 native 빌드와 각각 1,634시험을 통과했다. 태그·latest·본문·8자산·업데이트 피드를 검증했고, 이 PC에는 공개 해시를 확인한 공식 Setup으로 설치했다. 설치 검증 당시 정상 종료·재시작 뒤에도 Full 1,188파일이 일치했다.
- **설정·창의 관측 시점**: 설치 검증 때 PID4860의 43키는 수용한 설치 직전 기준과 비교해 확인 시각만 달랐고 실제/저장 1679×1010(1,1)이 유지됐다. 준비 정상 종료의 기하 세 키 저장과 DPI144→96·작업 영역 축소에 따른 화면 밖 영역은 [설치 근거·검수 한계](DEVICE-CHECKS.md#a446)를 따른다. 이후 12월 1일 읽기 전용 인수에서는 앱 프로세스가 없었고 43키 중 `window.maximized`만 false→true로 달라졌다. 원인은 미확정이며 현재 설정을 과거 값으로 되돌리지 않았다. Test 원본 28키와 시작 오류 로그 부재를 확인했다. 설치 성공 증거와 이후 관측을 구분하며 문서 점검을 새 앱 실행 검수로 세지 않는다.
- **현재 조사·복원 근거**: [A439 조사 근거](history/evidence-index.md#a439-interaction-current)의 `artifacts/a439-interaction-followup/normal-restoration-r15.json`은 검수 정상 종료·Test 최대화 한 키 원복·13파일 변형 제거·674소스·34글꼴/라이선스·정상 Test 진입점/배포 식별·probe/Details 부재·경고/오류 0의 정상 출력 복원을 연결한다. 최종 확인에서 앱·승인·wrapper 프로세스 0, WPR 미기록, Test 원본 28키·공식 43키 일치와 시작 오류 로그 부재를 확인했다. 측정 DLL/PDB는 별도로 보존했다. 새 정상 출력 UI 실행은 하지 않았고 native DLL은 기존 검증본을 재사용했다. r13/r14 복원·공식 창 실행/높이 한 키 복구와 A446 설치·보호 자료는 역사 근거로 보존한다.
- **보호 백업**: 최신 교체 전 v0.441.1은 `artifacts/a446-font-restore/pre-update-backup/`의 1,189파일이다. 원본 전후·사본 독립 해시와 설치 직전 재검증을 통과했다. 이전 `artifacts/a446-review/pre-update-backup/`의 v0.441.0·원래 46키와 보충 43키, A445/A444 이하 보호본은 불변이다. [보호 자료 위치](history/evidence-index.md#protected-material)를 따른다.
- **작업 환경**: `C:/Users/tsusa/github/kotu`의 master를 유지한다. 사용자 `.codex/`는 작업·검사 입력에서 제외하며 추적하지 않는다. 공식 앱 업데이트·재시작과 별도 검수 앱의 상시 승인은 [공식 절차](development/official-release-and-install.md), 문서 정리는 [완료·인계 절차](development/maintenance-notes.md#document-lifecycle)를 따른다.

## 열린 작업과 다음 시작점

- **선택 작업 완료**: [A446](history/requirements-completed-index.md#a446)의 구현·로컬 검수·커밋/즉시 push·공식 배포·지정 PC 설치를 마쳤다. 본문 선택기가 없어 본문·앱 지정 평문/Markdown 코드까지 포함했고 아이콘·문서 자체 서식은 보존했다. 인쇄 도구 오류는 실제 제품 페이지 검수로 보완했다. 임의 Unicode·Windows 인쇄 드라이버·물리 출력과 20% 문자별 정밀 판정 등 [검수 한계](DEVICE-CHECKS.md#a446)는 유지한다. 새 백로그는 별도 선택 없이 시작하지 않는다.
- **A441 다음 배포 재확인**: 12월 3일 사용자 선택에 따라 다음 배포 때 업데이트 조회를 다시 확인한다. 12월 2일 조사에서 당시 원격 Full 0.441.1 선택을 확인했으나 HTTP 응답 부재로 [원인은 미확정](REQUIREMENTS.md#a441)이다. 현재 비인증 격리 조회 일치와 12개 모의 조건 검증은 과거 해결이나 공식 앱 Updates 성공을 뜻하지 않는다. 다음 공개 직후 앱 로그와 정확한 요청 조건의 목록/피드·응답 시각을 함께 보존하고 차이 여부를 비교한다. [근거와 재현 도구](history/evidence-index.md#a441-update-check), `artifacts/a441-update-check/checkpoint.json`을 이어 쓴다.
- **선택된 A439 다음 조사**: [현재 관측과 한계](features/shell/design-library-A427.md#a439-current-latency)를 따른다. r15는 관리자 ready/go와 짧은 ETW 수집을 마쳤으나 1280×754의 Archive 선진입 유휴에서 High 100ms 초과는 재현되지 않았다. 같은 QPC 3개 상충으로 타임라인의 보수적 제한을 유지한다. r12→r11의 비용 이동량·삭제 효과·반복 High 원인은 미확정이다. 동일 QPC 상충의 해석과 기하·가시 트리·초기/재방문·조작 순서·도구 조건을 대조한 뒤 긴 High 재현 구간을 UI native TID의 ETW와 연결한다. 작은 창 유휴 반복을 수리로 세지 않는다. r15의 RDP 재연결 뒤 관리자 실행은 성공했으나 승인창 표시·승인 주체/방법과 r13/r14 실패 원인은 미확정이다. 원본 ShowEntries 호출·치수·선택·초점·앵커·이름 변경·캐시 0.25를 보존한다. `artifacts/a439-interaction-followup/checkpoint.json`에서 잇고 UI 전 앱·작업·설정을 다시 관측한다.
- **A442 후속 조건**: 과거 [위치·DPI 차이](REQUIREMENTS.md#a442)의 최초 원인은 미해결이다. 이번 정상 저장·재시작 성공을 과거 인과 해결로 확대하지 않는다.
- **선택 밖 범위**: A438 HWP/PDF 검색은 현재 버전에도 포함된다. 실제 IME·고대비/DPI·암호/초대형/빠른 교체, A418 테스트판 동시 설치 중 웹 업데이트, 녹음·녹화 실제 검수와 A406/A407 보류를 [DEVICE-CHECKS](DEVICE-CHECKS.md)·[REQUIREMENTS](REQUIREMENTS.md#open-work)에 유지한다. 남은 결정과 확정 사양은 각각 요구사항과 [기능 정본](features/product-contracts.md)에서 관리한다.

이전 세션의 배포·관측·정정 근거는 [공유 근거 색인](history/evidence-index.md)에서 찾는다. 완료·인계 때 이 파일은 최신 상태와 바로 다음 행동으로 고쳐 쓴다.
