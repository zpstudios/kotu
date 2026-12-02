# KOTU 현재 상태와 인수인계

## 현재 상태

- **공식 배포·지정 PC**: v0.442.0, 제품 커밋 `2eee4bf1ecbae0dafb3579767867be847381a5d7`. [공식 릴리스](https://github.com/zpstudios/kotu/releases/tag/v0.442.0). A446 Windows 기본 글꼴을 편집 본문까지 통일했다. 정확한 제품 커밋의 build·release가 전체 native 빌드와 각각 1,634시험을 통과했다. 태그·latest·본문·8자산·업데이트 피드를 검증했고, 이 PC에는 공개 해시를 확인한 공식 Setup으로 설치했다. 설치 검증 당시 정상 종료·재시작 뒤에도 Full 1,188파일이 일치했다.
- **설정·창의 관측 시점**: 설치 검증 때 PID4860의 43키는 수용한 설치 직전 기준과 비교해 확인 시각만 달랐고 실제/저장 1679×1010(1,1)이 유지됐다. 준비 정상 종료의 기하 세 키 저장과 DPI144→96·작업 영역 축소에 따른 화면 밖 영역은 [설치 근거·검수 한계](DEVICE-CHECKS.md#a446)를 따른다. 이후 12월 1일 읽기 전용 인수에서는 앱 프로세스가 없었고 43키 중 `window.maximized`만 false→true로 달라졌다. 원인은 미확정이며 현재 설정을 과거 값으로 되돌리지 않았다. Test 원본 28키와 시작 오류 로그 부재를 확인했다. 설치 성공 증거와 이후 관측을 구분하며 문서 점검을 새 앱 실행 검수로 세지 않는다.
- **현재 근거**: `artifacts/a446-font-restore/`의 `checkpoint.json`은 완료 상태와 인수 관측, `ui-validation.json`·`print-layout-probe.json`은 로컬 UI·실제 인쇄 페이지·정상 출력 복원, `official-ci.json`·`official-release/verification.json`·`installed-release-final.json`은 공식 CI·공개 자산·설치 검증을 연결한다. `final-documentation-ci.json`은 설치 기록 커밋의 CI 성공·공개 배포 불변 확인이다. [공유 근거 색인](history/evidence-index.md)에서 이전 조사·정정·A439 근거도 회수한다.
- **보호 백업**: 최신 교체 전 v0.441.1은 `artifacts/a446-font-restore/pre-update-backup/`의 1,189파일이다. 원본 전후·사본 독립 해시와 설치 직전 재검증을 통과했다. 이전 `artifacts/a446-review/pre-update-backup/`의 v0.441.0·원래 46키와 보충 43키, A445/A444 이하 보호본은 불변이다. [보호 자료 위치](history/evidence-index.md#protected-material)를 따른다.
- **작업 환경**: `C:/Users/tsusa/github/kotu`의 master를 유지한다. 사용자 `.codex/`는 작업·검사 입력에서 제외하며 추적하지 않는다. 공식 앱 업데이트·재시작과 별도 검수 앱의 상시 승인은 [공식 절차](development/official-release-and-install.md), 문서 정리는 [완료·인계 절차](development/maintenance-notes.md#document-lifecycle)를 따른다.

## 열린 작업과 다음 시작점

- **선택 작업 완료**: [A446](history/requirements-completed-index.md#a446)의 구현·로컬 검수·커밋/즉시 push·공식 배포·지정 PC 설치를 마쳤다. 본문 선택기가 없어 본문·앱 지정 평문/Markdown 코드까지 포함했고 아이콘·문서 자체 서식은 보존했다. 인쇄 도구 오류는 실제 제품 페이지 검수로 보완했다. 임의 Unicode·Windows 인쇄 드라이버·물리 출력과 20% 문자별 정밀 판정 등 [검수 한계](DEVICE-CHECKS.md#a446)는 유지한다. 새 백로그는 별도 선택 없이 시작하지 않는다.
- **선택된 A441 조사 결과·다음 조건**: 12월 2일 조사에서 당시 앱 로그의 원격 Full 0.441.1 선택을 확인했다. 같은 라이브러리의 비인증 격리 조회와 수동 목록은 현재 v0.442.0으로 일치했고 12개 모의 조건을 확인했다. 공식 앱 실행·다운로드/설치 검수는 아니며 앱·설정·제품 코드는 변경하지 않았다. 당시 HTTP 응답 부재로 [원인은 열린 상태](REQUIREMENTS.md#a441)다. 다음 공개 직후 차이가 재현되면 정확한 요청 조건의 목록/피드와 앱 로그를 함께 수집한다. [근거와 재현 도구](history/evidence-index.md#a441-update-check), `artifacts/a441-update-check/checkpoint.json`에서 잇는다. 현재 일치를 과거 해결로, 기존 Setup 설치를 Updates 성공으로 세지 않는다.
- **A442·A439 후속 조건**: 과거 [위치·DPI 원인](REQUIREMENTS.md#a442)과 [입력 지연·첫 WinUI 종료](REQUIREMENTS.md#a439)는 미해결 범위를 유지한다. 이번 정상 저장·재시작 성공을 과거 인과 해결로 확대하지 않는다. 기존 A439의 100ms 초과 대기와 첫 Archive 전환 Low 대기, 전체 체감·GC·스킨 인과·미관측 조건은 [검수 기록](DEVICE-CHECKS.md#a439)을 따른다.
- **선택 밖 범위**: A438 HWP/PDF 검색은 현재 버전에도 포함된다. 실제 IME·고대비/DPI·암호/초대형/빠른 교체, A418 테스트판 동시 설치 중 웹 업데이트, 녹음·녹화 실제 검수와 A406/A407 보류를 [DEVICE-CHECKS](DEVICE-CHECKS.md)·[REQUIREMENTS](REQUIREMENTS.md#open-work)에 유지한다. 남은 결정과 확정 사양은 각각 요구사항과 [기능 정본](features/product-contracts.md)에서 관리한다.

이전 세션의 배포·관측·정정 근거는 [공유 근거 색인](history/evidence-index.md)에서 찾는다. 완료·인계 때 이 파일은 최신 상태와 바로 다음 행동으로 고쳐 쓴다.
