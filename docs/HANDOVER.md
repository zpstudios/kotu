# KOTU 현재 상태와 인수인계

## 현재 상태

- **공식 배포·지정 PC**: v0.442.0, 제품 커밋 `2eee4bf1ecbae0dafb3579767867be847381a5d7`. [공식 릴리스](https://github.com/zpstudios/kotu/releases/tag/v0.442.0). A446 Windows 기본 글꼴을 편집 본문까지 통일했다. 정확한 제품 커밋의 build·release가 전체 native 빌드와 각각 1,634시험을 통과했다. 태그·latest·본문·8자산·업데이트 피드를 검증했고, 이 PC에는 공개 해시를 확인한 공식 Setup으로 설치했다. 설치 검증 당시 정상 종료·재시작 뒤에도 Full 1,188파일이 일치했다.
- **설정·창의 관측 시점**: 설치 검증 때 PID4860의 43키는 수용한 설치 직전 기준과 비교해 확인 시각만 달랐고 실제/저장 1679×1010(1,1)이 유지됐다. 준비 정상 종료의 기하 세 키 저장과 DPI144→96·작업 영역 축소에 따른 화면 밖 영역은 [설치 근거·검수 한계](DEVICE-CHECKS.md#a446)를 따른다. 이후 12월 1일 읽기 전용 인수에서는 앱 프로세스가 없었고 43키 중 `window.maximized`만 false→true로 달라졌다. 원인은 미확정이며 현재 설정을 과거 값으로 되돌리지 않았다. Test 원본 28키와 시작 오류 로그 부재를 확인했다. 설치 성공 증거와 이후 관측을 구분하며 문서 점검을 새 앱 실행 검수로 세지 않는다.
- **현재 조사·검수 출력**: [A439 근거](history/evidence-index.md#a439-interaction-current)의 r18 원문·측정 네 파일과 r19 실패·15파일 원복·정상 Test publish 근거를 보존했다. r19는 관리자 ready 전에 끝나 측정이 없고 실제 승인창 표시·취소 주체/이유는 미확정이며 현재 승인 대기는 없다. r20 native 판독과 별도 ETLX 대조는 저장 바이트·getter를 구분해 이전 8,081개 미결합의 PID 보충 차이를 확인했다. 실제 DLL의 Ready PID override는 태그 소스와 달라 IL로 별도 확인했다. 독립 스택 귀속·지연 인과는 미확정이다. Test 원본 28키·공식 43키와 정상 출력은 불변이며 75초 타이머의 실제 작동·직렬화와 새 정상 UI는 미검증이다. 이전 설치·보호 근거는 불변이다.
- **보호 백업**: 최신 교체 전 v0.441.1은 `artifacts/a446-font-restore/pre-update-backup/`의 1,189파일이다. 원본 전후·사본 독립 해시와 설치 직전 재검증을 통과했다. 이전 `artifacts/a446-review/pre-update-backup/`의 v0.441.0·원래 46키와 보충 43키, A445/A444 이하 보호본은 불변이다. [보호 자료 위치](history/evidence-index.md#protected-material)를 따른다.
- **작업 환경**: `C:/Users/tsusa/github/kotu`의 master를 유지한다. 사용자 `.codex/`는 작업·검사 입력에서 제외하며 추적하지 않는다. 공식 앱 업데이트·재시작과 별도 검수 앱의 상시 승인은 [공식 절차](development/official-release-and-install.md), 문서 정리는 [완료·인계 절차](development/maintenance-notes.md#document-lifecycle)를 따른다.

## 열린 작업과 다음 시작점

- **선택 작업 완료**: [A446](history/requirements-completed-index.md#a446)의 구현·로컬 검수·커밋/즉시 push·공식 배포·지정 PC 설치를 마쳤다. 본문 선택기가 없어 본문·앱 지정 평문/Markdown 코드까지 포함했고 아이콘·문서 자체 서식은 보존했다. 인쇄 도구 오류는 실제 제품 페이지 검수로 보완했다. 임의 Unicode·Windows 인쇄 드라이버·물리 출력과 20% 문자별 정밀 판정 등 [검수 한계](DEVICE-CHECKS.md#a446)는 유지한다. 새 백로그는 별도 선택 없이 시작하지 않는다.
- **A441 다음 배포 재확인**: 12월 3일 사용자 선택에 따라 다음 배포 때 업데이트 조회를 다시 확인한다. 12월 2일 조사에서 당시 원격 Full 0.441.1 선택을 확인했으나 HTTP 응답 부재로 [원인은 미확정](REQUIREMENTS.md#a441)이다. 현재 비인증 격리 조회 일치와 12개 모의 조건 검증은 과거 해결이나 공식 앱 Updates 성공을 뜻하지 않는다. 다음 공개 직후 앱 로그와 정확한 요청 조건의 목록/피드·응답 시각을 함께 보존하고 차이 여부를 비교한다. [근거와 재현 도구](history/evidence-index.md#a441-update-check), `artifacts/a441-update-check/checkpoint.json`을 이어 쓴다.
- **선택된 A439 다음 조사**: [현재 관측·조건](features/shell/design-library-A427.md#a439-current-latency)과 `artifacts/a439-interaction-followup/checkpoint.json`을 따른다. r20 저장 헤더/getter 대조 뒤에도 독립 스택 연결은 0이며 원시 수명 경계·전체 버전 의미·스택/키 귀속은 남았다. 실제 DLL과 태그 소스를 동일시하지 않고 변환 경고·기존 taint와 r15 긴 High 비재현을 유지한다. r18 전체는 비교 부적격이다. 다음 실측은 고유 r21 이상으로 준비하고 앱·설정·승인/recording 상태를 새로 확인한다. 만료된 r19 요청을 자동 재요청하지 않는다. 관리자 ready 뒤 Test 배율 100%·DPI192·최대화·보이는 Archive에서 Ctrl+Shift+F10으로 시작, go 뒤 30초 동안 입력·캡처·UIA·파일 작업 없이 수집한다. 자동 저장의 실제 시각·1회 tick·손실·양쪽 가시 기하를 검증한다. 수동 중단도 F10이며 F11은 쓰지 않는다. 종료 후 측정 네 파일 보존·정확한 manifest 원복·정상 publish를 마친다.
- **A442 후속 조건**: 과거 [위치·DPI 차이](REQUIREMENTS.md#a442)의 최초 원인은 미해결이다. 이번 정상 저장·재시작 성공을 과거 인과 해결로 확대하지 않는다.
- **선택 밖 범위**: A438 HWP/PDF 검색은 현재 버전에도 포함된다. 실제 IME·고대비/DPI·암호/초대형/빠른 교체, A418 테스트판 동시 설치 중 웹 업데이트, 녹음·녹화 실제 검수와 A406/A407 보류를 [DEVICE-CHECKS](DEVICE-CHECKS.md)·[REQUIREMENTS](REQUIREMENTS.md#open-work)에 유지한다. 남은 결정과 확정 사양은 각각 요구사항과 [기능 정본](features/product-contracts.md)에서 관리한다.

이전 세션의 배포·관측·정정 근거는 [공유 근거 색인](history/evidence-index.md)에서 찾는다. 완료·인계 때 이 파일은 최신 상태와 바로 다음 행동으로 고쳐 쓴다.
