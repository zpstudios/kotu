# KOTU 요구사항 — 실제 남은 일

개발·조사·미확정 결정과 착수 조건만 둔다. 완료 결과·후보의 영구 주소는 [결과 색인](history/requirements-completed-index.md), 구현 후 검수는 [DEVICE-CHECKS](DEVICE-CHECKS.md), 확정 사양은 [제품 계약](features/product-contracts.md)이 정본이다. 미선택 항목은 착수 승인이 아니다. 마지막 등록 번호는 **A463**, 마지막 후보 번호는 **44**이다.

<a id="open-work"></a>
## 열린 작업과 보류

| ID | 상태 | 남은 일 유형 | 남은 일·착수 조건 | 근거 |
|---|---|---|---|---|
| <a id="a463"></a>A463 | 조사 | 조사 | HWP를 열 때 쪽 서식이 사라지는 [제보](history/requirements-completed-index.md#a463)다. [안내문·버튼 대조](history/evidence-index.md#a463-hwp)만으로 실행 버전을 확정할 수 없다. 캡처한 환경에서 Settings → About의 버전과 같은 문서의 현행 쪽 보기 결과를 확인한다. 최신판에서도 재현되면 비식별 예제로 쪽 보기 실패와 쪽 안의 배치 차이를 구분한다. | [A45 쪽 보기](features/editor/office-text-preview-A45.md) |
| <a id="a441"></a>A441 | 조사 | 조사 | 12월 3일 선택한 다음 공개 직후 재확인은 v0.442.1에서 수행했고 격리·공식 앱 조회가 일치했다. v0.442.0 공개 뒤 원격 Full 0.441.1을 선택한 당시 로그는 확인했으나 HTTP 응답 부재로 원인은 미확정이다. 12월 2일 비인증 격리 조회에서는 차이가 재현되지 않았다. 새 로그·화면과 정확한 URL·헤더의 격리 응답을 보존했다. 과거 차이는 미재현이며, 다시 발생하면 해당 앱의 요청/응답을 확보해 공개·캐시 지연과 제품 문제를 구분한다. 현재 일치를 과거 원인 해결로, 공식 Setup 설치를 Updates 성공으로 세지 않는다. | [원요구·구현](history/requirements-completed-index.md#a441) · [관측·한계](DEVICE-CHECKS.md#a441) · [조사 근거](history/evidence-index.md#a441-update-check) |
| <a id="a442"></a>A442 | 조사 | 조사 | 과거 업데이트·활성화와 함께 관측한 위치·DPI 차이의 최초 발생 원인은 전체가 특정되지 않았다. 추가 재현 시 조작·배율·실제 창과 저장값·종료 저장 순서를 함께 보존해 원인을 좁힌다. 시작 크기 제한·전체화면 복귀 수리와 구버전 종료 저장의 확인된 영향만으로 이전 차이의 인과 전체를 단정하지 않는다. | [원요구·수리 결과](history/requirements-completed-index.md#a442) · [통과·미관측 경계](DEVICE-CHECKS.md#a442) |
| <a id="a439"></a>A439 | 보류 | 조사 | 12월 3일 선택·12월 11일 1번 재선택한 메뉴·버튼·전환 지연 조사다. 첫 Archive·선택 복원·Loaded 전후 트리 비용과 반복 High를 분리하며 r12/r11 비용 이동량·호출 삭제 효과는 미확정이다. r22는 손실·같은 QPC 상충으로 인과 미확정, r23은 관리자 요청 취소 오류로 수집 미시작이다. 12월 13일 사용자 요청으로 보류했다. 재개 지시 전에는 수집하거나 관리자 승인을 다시 요청하지 않는다. 실제 DPI·기하·앱 배율·트리·순서·캐시·외부 활동과 조작/무간섭 구간을 구분하고 실제 대기·수명·손실을 검증한다. r18 비교 부적격·r19 실패·r20 독립 스택 미연결, 실제 DLL/태그·원시 수명·버전·스택/키 귀속·CSwitch 규약 한계와 r15 taint를 유지한다. 승인창 주체/방법·r13/r14 실패·r23 취소 원인은 미확정이다. 비재현을 해결로 세거나 배율·스킨·CPU·UIA 인과를 임의 귀속하지 않는다. 수리 때 치수·선택·초점·앵커·이름 변경·원본 호출·캐시0.25를 보존한다. `baseline-menu-r1` 종료는 재현 시 조작·WER/덤프로 조사한다. | [원요구·제품 수리](features/shell/design-library-A427.md#a439) · [현재 실측·미확정 범위](features/shell/design-library-A427.md#a439-current-latency) · [검수 경계](DEVICE-CHECKS.md#a439) · [다음 행동](HANDOVER.md) |
| <a id="a447"></a>A447 | 조사 | 조사 | [응답 누락](history/evidence-index.md#a447-startup-bound)과 과거 20초 제보의 인과는 미확정이다. [비교·창 복귀](history/evidence-index.md#a462-sequence)에서 비활성 창의 숫자 누락이 남았다. p07 후속·p08 첫 WebView 전환 호출과 실제 최초 표시·입력 시각을 구분한다. [v0.442.12 실측](history/evidence-index.md#a447-text-speed)에서 숨김 실행·활성화 후 한·영 클릭 전 Enter 미확인. 이후 [초기화·초점](history/evidence-index.md#a447-editor-start)을 수리했다. [본문](history/evidence-index.md#a447-editor-return)·[검색란](history/evidence-index.md#a447-search-return) 복귀 첫 키와 [최초 입력 시각](history/evidence-index.md#a447-input-probe)을 구분한다. [준비 실패·조합 보호](history/evidence-index.md#a460-sequence) 이후에도 실제 한글 조합 중 복귀는 미확인이다. 원본 재요청 금지. 다른 실행 조건·내부 응답·늦은 입력으로 개선율을 단정하지 않는다. p05 12만 줄 WebView 이상값 원인 미확정. [픽셀 검수](DEVICE-CHECKS.md#a447) 준수. A439·기존 입력/스크롤과 구분한다. | [원요구·제보](history/requirements-completed-index.md#a447) · [근거](history/evidence-index.md#a447-text-open) |
| <a id="a19"></a>A19 | 미착수 | 결정 | H/W 랭킹 제출의 서버·전송·개인정보 범위와 제출 정책을 정한다. 장기 후보이며 착수는 별도 선택한다. | [A19](history/requirements-completed-index.md#a19) |
| <a id="a45"></a>A45 | 부분 | 개발 | ODT 저장 경계, ODP 그룹 배치, 막대·선·원형 그래프와 저장 수식 결과·표기의 [확대 범위](history/evidence-index.md#a462-sequence)를 지킨다. [지원 범위 밖](history/evidence-index.md#a460-sequence)의 정밀 조판과 그래프·수식 호환성은 추가 검토한다. 한글 원본 정밀 비교는 검수에서 관리하며 원본 편집·저장·인쇄와 암호·DRM·배포용 HWP/HWP 3.x는 지원 범위 밖이다. | [지원 범위](features/editor/office-text-preview-A45.md) |
| <a id="a115"></a>A115 | 보류 | 개발 | 네이티브 TextBox 커서 색 변경은 API 제약으로 보류한다. 기본 편집기 커서의 설치본 가독성 확인은 검수 문서에서 관리한다. | [구현 결과](history/requirements-completed-index.md#a115) · [검수](DEVICE-CHECKS.md#editor) |
| <a id="a363"></a>A363 | 백로그 | 결정 | 광고 서버·분석 기능의 데이터 수집 범위, 서버·도구·일정과 착수 여부를 정한다. | [A363](history/requirements-completed-index.md#a363) |
| <a id="a380"></a>A380 | 조사 | 조사 | All Readable 전환 중 원인 불명 종료. 새 재현의 전환 순서·현재/회전 로그·WER/덤프로 원인을 좁힌다. 파일 경로·내용·예외 메시지를 진단 로그에 추가하지 않는다. [다중 창·F11 시험](history/evidence-index.md#a380-switch-probe)은 기본 경로 2회와 내부 목록 직접 열기 2회 모두 종료 미재현. 당시 원인 스택은 미확인이다. | [제보·진단 경계](history/requirements-completed-index.md#a380) |
| <a id="a399"></a>A399 | 조사 | 조사 | [실제 상태 표본](history/evidence-index.md#a460-sequence)과 [재확인](history/evidence-index.md#a462-sequence)에서 관측하지 못한 전송 중 전환과 원래 제보 파일의 최초/재진입/Refresh 차이를 구분한다. 원본 강제 다운로드·무한 UI 재시도 금지. 원본 부재를 매 세션 반복 질문하지 않는다. | [조사](features/explorer/onedrive-thumbnail-investigation-A399.md) · [검수 경계](DEVICE-CHECKS.md#image-cloud) |
| <a id="a406"></a>A406 | 보류 | 개발 | 메뉴 약 3초 누름 빠른 녹음·H/W 상태 표시를 구현한다. 2026-11-10/14 보류 유지: 재개 승인 전 구현·실녹음 금지. H/W 수집 주기 유지안은 아직 확정할 결정이다. | [설계·정책](features/recording/quick-recording-A406-A407.md) |
| <a id="a407"></a>A407 | 보류 | 개발 | 빠른 녹음 중 닫기→트레이·전용 표시를 구현한다. A406과 함께 미구현·미배포이며 재개 승인 전 착수하지 않는다. | [설계·닫기 정책](features/recording/quick-recording-A406-A407.md) |

**사용자 판단 대기** — 셸 키 진단 스트립(`diag.shellKeyOverlay`) 제거는 별도 지시와 A309 실기기 확인을 기다린다. 기본 꺼짐을 유지한다. [판단 근거](https://github.com/zpstudios/kotu/blob/070e21af070996ba3d78fb440db9b4552f75a723/docs/HANDOVER.md#L1813-L1815)

<a id="candidates"></a>
## 미해결 후보

번호는 기존 1–44를 유지한다. 현 구현과 대조 전 결함·미구현으로 단정하지 않는다. 원문 행과 종료된 후보는 [후보 결과 색인](history/requirements-completed-index.md#candidate-results)에서 회수한다. 승격·종결 때 이 표의 행을 제거하고 같은 영구 색인 행을 갱신한다.

| 후보 | 상태 | 남은 일 유형 | 남은 일·판단 조건 |
|---|---|---|---|
| <a id="candidate-2"></a>2 | 재확인 | 조사 | 이미지 ←/→가 숨김 이미지에 도달하는지. A346의 표시 순서 통합과 먼저 대조. |
| <a id="candidate-3"></a>3 | 재확인 | 조사 | A108 안내 문구 세로 중앙 잔존·버튼/표면 동반 정렬. |
| <a id="candidate-6"></a>6 | 결정 대기 | 결정 | 영상·오디오·H/W 드라이브 줄. 사용자 선택 전 추가하지 않음. |
| <a id="candidate-7"></a>7 | 결정 대기 | 결정 | 페이지·탐색 조작의 버튼화. 현재 A349 등과 범위 재대조. |
| <a id="candidate-12"></a>12 | 대조 후 판단 | 조사 | 마크다운 렌더 트리 분할. A193 완료 범위와 남은 대형 입력을 대조. |
| <a id="candidate-15"></a>15 | 부분 | 조사 | 창 모드 확대·커서 숨김의 남은 범위와 오디오 pause 부상 계약을 확인한다. |
| <a id="candidate-18"></a>18 | 결정 대기 | 결정 | 우측 정보 패널 드롭을 모듈 기준 라우팅과 맞출지. |
| <a id="candidate-21"></a>21 | 재확인 | 조사 | 회전 후 하단 바·정보 패널 해상도 축 스왑. A398 완료 범위와 대조. |
| <a id="candidate-22"></a>22 | 재확인 | 조사 | S4×전체화면 스냅샷 겹침. A305가 옛 스냅샷을 폐지했으므로 전제부터 확인. |
| <a id="candidate-26"></a>26 | 보류 | 조사 | 비관리자 NVMe 온도 조회는 추정. 실기기 성립을 먼저 확인한 뒤 Core 훅 검토. |
| <a id="candidate-29"></a>29 | 조건부 보류 | 결정 | 센서 승격 수집 서비스 상주. 전체 센서 무승격 수요가 생길 때 별도 등록. |
| <a id="candidate-30"></a>30 | UX 후보 | 조사 | 바 버튼 클릭 직후 Enter 재실행은 ButtonBase 정상 우선순위. 불편 재현 시 포커스 이동 검토. |

## 이전 주소 호환

분리 전 발급한 주소만 유지한다. 새 참조는 결과 색인의 A번호·후보 주소를 사용하며 완료 때 호환 링크를 추가하지 않는다.

<a id="current-decisions"></a>[현재 확정 사양·결정](features/product-contracts.md)

<a id="a112"></a>[A112](history/requirements-completed-index.md#a112)
<a id="a142"></a>[A142](history/requirements-completed-index.md#a142)
<a id="a281"></a>[A281](history/requirements-completed-index.md#a281)
<a id="a398"></a>[A398](history/requirements-completed-index.md#a398)
<a id="a401"></a>[A401](history/requirements-completed-index.md#a401)
<a id="a418"></a>[A418](history/requirements-completed-index.md#a418)
<a id="a419"></a>[A419](history/requirements-completed-index.md#a419)
<a id="a420"></a>[A420](history/requirements-completed-index.md#a420)
<a id="a421"></a>[A421](history/requirements-completed-index.md#a421)
<a id="a422"></a>[A422](history/requirements-completed-index.md#a422)
<a id="a423"></a>[A423](history/requirements-completed-index.md#a423)
<a id="a424"></a>[A424](history/requirements-completed-index.md#a424)
<a id="a425"></a>[A425](history/requirements-completed-index.md#a425)
<a id="a426"></a>[A426](history/requirements-completed-index.md#a426)
<a id="a427"></a>[A427](history/requirements-completed-index.md#a427)
<a id="a428"></a>[A428](history/requirements-completed-index.md#a428)
<a id="a429"></a>[A429](history/requirements-completed-index.md#a429)
<a id="a430"></a>[A430](history/requirements-completed-index.md#a430)
<a id="a431"></a>[A431](history/requirements-completed-index.md#a431)
<a id="a432"></a>[A432](history/requirements-completed-index.md#a432)
<a id="a433"></a>[A433](history/requirements-completed-index.md#a433)
<a id="a434"></a>[A434](history/requirements-completed-index.md#a434)
<a id="a435"></a>[A435](history/requirements-completed-index.md#a435)
<a id="a436"></a>[A436](history/requirements-completed-index.md#a436)
