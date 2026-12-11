# A427 전체 UI 디자인과 선택 화면

## 범위와 현재 상태

2026-11-21 사용자는 좌우 패널·중앙 영역·하단 작업표시줄 등 전체 UI를 통일하는 11개 후보를 모두 제품에 반영하도록 승인했다. 이 다중 스킨 제공 승인은 아래 A439에서 철회됐다. v0.436.0부터 제품은 아래 A439의 단일 네이티브 인터페이스를 사용하며 다음 절들은 비활성화한 구현·결정의 근거도 보존한다. 원본 비교 시안은 로컬 `artifacts/ui-design-candidates/kotu-design-directions.html`, 사용자 첨부 화면은 같은 폴더의 `reference.png`에 있다. 시안의 마지막 CSS 재정의를 포함해 비교한다.

<a id="a439"></a>
## A439 다중 스킨 사용 철회와 원래 디자인 복원

2026-11-26 사용자는 여러 스킨 제공을 철회했다. 이미 구현한 디자인은 삭제하지 않고 제품에서 사용하지 않도록 한다. 스킨 전환을 도입하며 바꾼 구조와 호출 경로를 이전 버전과 대조하고, UI가 크게 느려졌다는 제보의 원인을 조사·수정한다. 래퍼 계층의 존재만으로 원인이라고 단정하지 않으며 코드상 비용과 실제 측정을 구분한다.

복원 기준은 원래 디자인의 테마와 상호작용이다. 버튼 등 조작부의 통일성 정리는 유지하고, 그 정리 이전의 코드·배치로 통째로 되돌리지 않는다. 현재 첫 번째 Original만 남기는 것으로도 충족하지 않는다. 사용자는 원래 메뉴에서 모듈명에 마우스를 올릴 때 보이던 그림자 같은 호버 표시가 일부 스킨에는 있으나 Original에는 빠졌다고 제보했다. 도입 전 구현·실제 화면과 비교해 이 표시 및 다른 누락 동작을 복원한다.

현재 선택 ID 등 기존 설정과 구현 자료는 보존한다. 비활성화한 런타임 경로, 성능 조사·측정과 복원한 시각 상태는 아래에 기록한다. A438 검색은 v0.435.0으로 공식 배포·설치했으며 A439와 제품 변경·배포 단위를 구분한다. [진행 범위](../../REQUIREMENTS.md#open-work) · [사용자 원요구](../../history/requirements-completed-index.md#a439)

### 2026-11-27 후속 재확인

사용자는 “메뉴 호버도 원래 수준으로 되돌려주고. 속도 문제도 해결하자.”고 요청하며, 과거·현재 버전을 직접 사용해 차이를 확인하는 방법과 프로그래밍적 차이에서 원인을 찾는 방법을 제시했다. 같은 A439의 계속 작업으로 두 접근을 함께 적용한다. 스킨 도입 전 실제 기준 버전과 v0.436.0에서 설정·자료·화면 크기·동작을 맞춰 비교하고, 재현한 긴 대기 구간을 코드 경로와 연결해 수정한다. 기존 v0.435.0 Original과 후보 비교를 도입 전 제품의 직접 비교로 바꾸어 부르지 않는다.

후속 제보에 따라 계측 없는 v0.436.0 검수본의 라이트 메뉴를 다시 열었다. 모듈 항목 강조가 매우 약했으므로 원래 수준으로 충분히 복원됐다는 판정은 정정한다. `artifacts/a439-review/product-light-menu-recheck-normal.png`·`product-light-menu-recheck-hover.png`는 메뉴 표시와 Archive 우클릭 후 포인터가 놓인 상태다. 순수 호버 입력 실험은 아니며 자동화 커서의 파란 효과를 제품 그림자로 세지 않는다. 원래 효과가 실제 DropShadow라는 요구도 발명하지 않는다. 검수본을 정상 종료하고 Test 원본 28키를 바이트 복원했으며 공식 앱은 조작하지 않았다. 다크 시작의 기존 관측은 유지하되 라이트의 충분한 강조나 전체 체감 속도 해결을 대신하지 않는다.

### 2026-11-30 지연 재제보

사용자는 여전히 느리며 스킨을 위해 추가했던 계층이 남았을 가능성을 제시했다. 후속 답변으로 **메뉴·버튼 클릭과 화면 전환**을 우선 재현 대상으로 지정했다. 기존 A439의 계속 조사이며 새로운 원인 확정이 아니다. 스킨 도입 전후의 활성 템플릿·구독·레이아웃·전환 시 동기 작업을 대조하고, 과거 측정의 입력 지연 미확정·UIA 및 도구 간섭 한계를 유지한다. 비활성 디자인 구현과 저장 설정은 기존 보존 지시에 따라 남긴다.

v0.441.0의 단계 복사본에만 제한된 메뉴·전환 마커와 기존 우선순위별 큐 계측을 넣었다. 라이트·DPI192·앱 배율 100%·최대화·같은 검수 폴더에서 Hardware→Settings→Archive→Hardware를 두 번 조작한 123.699초 동안, 성공한 메뉴의 Opening→Opened는 5.346–8.557ms였다. ItemClick→Loaded 뒤 첫 Rendering은 Settings 81.044/47.420ms, Archive 366.335/37.996ms, Hardware 39.236/37.635ms였다. 이는 앱 콜백 간 진행 시간이며 물리 입력·GPU 표시·탐색기 전체 준비 완료 시간이 아니다. 한 메뉴 시도는 약 9ms 안에 Opening→Closed로 끝났고 24.2초 뒤 재클릭으로 열렸다. 이를 24초 개방 지연이나 클릭 미접수로 해석하지 않는다.

큐 송신 시점의 최신 ItemClick으로 모듈 구간을 나누면 High 큐의 100ms 초과 44건과 500ms 초과 36건은 모두 Archive 체류 중이었다. 최대 High/Normal 대기는 709.875/709.997ms, Rendering 간격은 754.612ms였고 해당 긴 High/Normal 구간의 GC 정지는 0이었다. Settings와 Hardware의 High 최대는 각각 16.693/65.512ms였다. 시작 메타데이터는 Hardware 루트만 관측했으므로 이후 Archive 구조의 증거로 쓰지 않는다.

이어 Archive에서 메뉴를 닫고 입력·캡처 없이 기다린 회차는 실제 168.115초였다. 30초 계획은 문맥 압축으로 길어졌으며 포인터는 메뉴 버튼에 있고 tooltip이 보였다. 전후 각 5초를 뺀 158.115초에서도 High/Normal/Low 각각 500ms 초과 73건, 최대 794.787/794.813/795.734ms, Rendering 최대 887.837ms를 관측했다. 긴 큐 구간의 GC 정지는 0이지만 전체 회차의 GC 정지는 55.335ms였다. 두 회차의 overflow는 0이며 종료 시 미완료 표본은 완료 지연 집계에서 제외했다. 더 큰 최대값을 회귀 배수로 해석하지 않는다.

이 유휴 회차의 측정 전 메타데이터는 TileGrid 3항목·실현 3개·캐시 0.25와 왼쪽 TreeViewList 126항목·실현 126개·캐시 4·가시 인덱스 0–54를 함께 기록했다. 루트 2,038노드에서 DesignOverlay/DesignSurface는 0이었으며 분리된 팝업·구독 상태까지 검사한 것은 아니다. 현재 MultiSkinEnabled=false로 연결·갱신 경로는 조기 반환하지만 attached property·정적 초기화·역할 메타데이터 연결은 남는다. 존재만으로 반복 대기의 원인이라고 판정하지 않는다. 제품의 폴더 트리 XAML·드라이브 줄은 스킨 직전과 같고 폴더 열거는 워커다. 이를 아래의 네이티브 스택·트리 분리 대조와 함께 판단한다.

첫 두 회차의 원문은 `artifacts/a446-review/results/interaction-menu-transition-r1.json`·`interaction-archive-idle-r2.json`, 대응 actions/PNG와 `interaction-analysis.json`이다. `summarize-interaction.ps1`로 재집계하며 계측/빌드 manifest와 정상 기준 화면을 함께 보존한다. 당시 검수 앱 정상 종료 후 Test 원본 28키를 바이트 복원했고 공식 설정 46키와 공식 PID4084는 유지됐다. `measurement-restoration.json`·`product-build-verification.json`은 진단 없는 정상 Test 출력 재빌드·674소스/34글꼴·라이선스 대조를 연결한다. native DLL은 기존 공식 검증본 재사용이며 제품 전체 시험·새 공식 배포를 대신하지 않는다.

### 폴더 트리 분리 대조와 초기 캐시 후보

계측 없는 정상 v0.441.0 검수본의 Archive 유휴 상태에서 시간 측정과 분리해 네이티브 스택 세 개를 수집했다. 같은 PID7736·UI 스레드5796에서 r3-1은 메시지 대기였고, r3-2/3은 `TreeViewItemDataAutomationPeer`와 `CrossProcess_BulkFetch`를 포함했다. 폴더 트리 접근성 순회가 UI 스레드에서 처리되는 관측 근거다. 외부 UIA 요청자의 신원과 각 작업의 점유 시간은 특정하지 않았으며, 덤프 수집 자체의 간섭과 단일 시점 스택을 지연 시간으로 해석하지 않는다.

별도 계측 검수 프로세스 안에서 중앙 TileGrid 3항목과 치수를 유지하고 루트 펼침→접힘→재펼침을 대조했다(r4–r6). 각 회차의 전후 5초를 제외한 분석 시간은 30.596/31.656/29.609초이고, High 큐 500ms 초과는 14/0/14건, 최대는 655.629/14.562/637.563ms였다. 트리 항목 수는 126/1/126, 캐시 인덱스는 0–125/0–0/0–125였다. 접힌 회차에도 `PanelChildrenCount`는 126으로 남았으므로 보관된 자식 수를 유효 캐시 범위나 현재 트리 항목 수와 혼동하지 않는다. 이 대조는 중앙 목록을 유지한 상태에서 확장 트리와 반복 대기의 관계를 좁혔다.

이미 생성된 트리의 `CacheLength`를 4→0.25→4로 바꾼 r7–r9와 0.25 적용 후 휠 왕복을 거친 r11에서는 속성값은 적용됐지만 항목 126개·캐시 인덱스 0–125·자식 126개가 유지됐다. 따라서 이 회차들은 캐시 범위를 실제 줄이지 못한 대조이며 작은 초기 캐시의 효과를 부정하는 근거로 쓰지 않는다. 기존 계측기·설정 계약은 보존하고 `prepare-tree-cache.ps1` 래퍼의 준비 구간에서만 해당 패널의 값을 바꿨다.

다음 후보는 단계 복사본의 `FolderTree.Resources`에 `ItemsStackPanel.CacheLength=0.25` implicit style 세 줄만 넣어 처음 생성할 때 적용했다. 제품 루트, 기본 템플릿·접근성 peer·치수·중앙 목록은 변경하지 않았다. r12에서는 트리 126항목·캐시 인덱스 0–68·자식 69개, 가시 인덱스 0–54를 확인했다. 전후 5초를 뺀 35.235초에서 High 최대 150.877ms, 100ms 초과 10건, 500ms 초과 0건이었다. 같은 프로세스에서 휠 +1200/−1200 왕복 후 유휴를 측정한 r13은 캐시 0–69·자식 71개였고 가시 범위는 같았다. 분석 29.946초에서 High 최대 152.045ms, 100ms 초과 10건, 500ms 초과 0건이었다. 트리 외 네 표면의 메타데이터는 r12와 같았으며 두 회차의 overflow는 0이었다.

위 단계 회차는 초기 캐시 범위를 줄이는 수리 후보를 뒷받침했다. r13 뒤 검수 앱을 정상 종료하고 Test 원본·공식 설정을 보존했으며 단계 변형과 무진단 Test 출력을 복원했다. 이후의 제품 적용·검수는 아래 기록과 구분한다. 원문·재집계·실패·복원 자료는 [공유 근거 색인](../../history/evidence-index.md)에서 회수한다.

### 초기 트리 캐시 수리의 제품 적용·검증

제품 `FileListOverlay.xaml`의 `FolderTree.Resources`에 같은 `ItemsStackPanel.CacheLength=0.25` 스타일 세 줄을 적용했다. 기본 TreeView 템플릿·접근성 peer·핸들러·치수·중앙 목록과 기존 비활성 스킨 구현·설정·글꼴은 유지한다. 기존 동작을 유지하는 성능 수리로 v0.441.1 patch를 선택했다. 로컬 8묶음 1,634시험, 20프로젝트 구조 검사, Standalone 빌드·배포 식별 IL, 정상 무진단 Test publish의 674소스·34글꼴/라이선스 대조를 통과했다. 로컬 native DLL은 기존 공식 검증본을 재사용했으므로 새 공식 전체 native CI를 대신하지 않는다.

버전 증가 전 제품 소스에 동일 계측기를 적용한 r14·r15의 원문 버전 표기는 0.441.0.0이다. `product-cache025-r14-build.json`은 기준 커밋과 당시 제품 소스 해시를 연결한다. 실제 90.647초 동안 Hardware→Settings→Archive→Hardware 두 순환, 메뉴 6회와 전환 6회를 기록했다. High 최대는 150.517ms, 100ms 초과 24건·500ms 초과 0건이었다. Low에는 511.657ms 한 건이 남았고 첫 Archive ItemClick 전 송신부터 전환 후 수신까지 걸쳤다. 이를 송신 당시 Settings만의 지연으로 단정하지 않는다. 첫 메뉴 Opening→Opened는 54.336ms, 나머지는 4.437–10.575ms였다. ItemClick→Loaded 뒤 첫 Rendering은 Settings 86.123/45.759ms, Archive 379.289/37.377ms, Hardware 38.734/69.550ms였다. 모든 메뉴나 전환이 빨라졌다는 결과가 아니다.

제품 유휴 r15는 실제 50.667초, 양 끝 5초를 제외한 분석 40.667초였다. 트리 126항목·캐시 0.25·인덱스 0–68·자식 69개·가시 0–54와 중앙 3항목을 확인했다. High 최대 144.988ms, 100ms 초과 19건·500ms 초과 0건이며 전체 회차 GC 정지는 22.155ms였다. 전체 GC와 긴 큐 표본의 GC를 구분한다. r1·r14 상호작용 무절삭, r2·r12·r13·r15 유휴 양 끝 5초 절삭의 공통 집계·누락/거절/미완료 표본·메타데이터는 `product-interaction-analysis.json`에 보존했다. 서로 다른 프로세스·실제 시간·초기/재방문·캐시·동시 공식 앱·외부 UIA·도구/계측 영향을 유지하며, 앱 콜백·큐 대기를 물리 입력이나 GPU 표시 시간으로 해석하지 않는다. 남은 대기 때문에 전체 체감 해결·성능 배수·스킨 인과를 주장하지 않는다.

정상 무진단 v0.441.1 검수 앱에서는 마우스로 트리 접기와 키보드 Right로 펼치기, End 마지막 항목·Home 루트, Tab/Down/Enter 자식 폴더 진입을 확인했다. 중앙 폴더 더블클릭, 부모 트리·Up 버튼 복귀와 앱 배율 100/125%의 트리 스크롤 왕복도 관측했다. `focused_element` 문자열은 필터 편집기로 남은 경우가 있었지만 화면 초점 윤곽과 키 입력 결과는 트리를 가리켰으므로 문자열만으로 초점 이탈을 단정하지 않는다. 접근성 트리의 항목 노출 확인을 전체 화면 읽기 프로그램 검증으로 확대하지 않는다.

사용자가 연결 복구를 알린 뒤 같은 정상 검수 프로세스에서 DPI192·작업 영역 5120×2064를 확인했다. 일반 창 2238×1346(16,1)에서 최대화 5146×2090(−13,−13)와 복귀를 관측했다. 125%는 앱 배율이며 다른 OS DPI 검수가 아니다. 작은 창으로 줄이는 시도는 성립하지 않아 통과로 세지 않는다. 캡처 `0x80070057`·입력 `0x80070005`와 사용자 모니터 변경에 따른 검수 중단은 연결 복구 후 재개한 환경 이력으로 보존하며 제품 원인으로 단정하지 않는다. 고대비·다른 DPI·전체 접근성 등 이전 미관측 범위는 [DEVICE-CHECKS](../../DEVICE-CHECKS.md#a439)에 유지한다.

검수 앱을 정상 종료해 프로세스 0을 확인하고 Test 원본 28키를 바이트 복원했다. 당시 공식 설정 46키·기존 PID4084와 임시 시작 오류 로그 부재는 유지했다. 이후 정확한 제품 커밋의 전체 native CI·공개 파일 검증과 새 v0.441.0 백업을 마쳤다. 공식 창 접근 거부와 도구 연결 중단은 해결된 이력으로 보존한다. 2026-12-01 재개 전 이미 달라진 43키·앱 배율 200%를 별도 보존했고, 준비 정상 종료가 관측된 실제 최대화에 맞춰 저장한 한 키의 변화만 구분했다. 원래 46키 백업은 수정하지 않았고 현재 설정을 과거 값으로 되돌리지 않았다. 공식 Updates로 v0.441.1을 설치한 뒤 별도 정상 종료·재시작까지 Full 1,188파일·현재 43키·실제/저장 기하·로그를 대조했다. 확인 시각 외 설정은 유지됐고 Test 원본과 시작 오류 로그 부재도 유지했다. 재개 전 변화의 원인이나 전체 지연 해결을 뜻하지 않는다. 화면·기하·중단·설정 보존·배포/설치 근거는 [근거 색인](../../history/evidence-index.md), 현재 상태는 [HANDOVER](../../HANDOVER.md)를 따른다.

<a id="a439-current-latency"></a>
### 2026-12-03 이후 조작 지연 조사

사용자가 A441은 다음 배포에서 재확인하고 A439 메뉴·버튼·화면 전환 조사를 계속하도록 선택했다. Windows 기본 글꼴 복원 후의 제품 소스를 별도 Test 단계에 복사해 조사했으며 제품 동작·버전은 변경하지 않았다. r1–r4 캡처는 1280×754이며 r2/r3 측정 전 메타데이터의 트리는 129항목·초기 캐시 0.25·자식 34개·가시 인덱스 25–53이었다. 과거 큰 화면·트리 126항목/자식 69개 조건과 다르고 측정 중 동시 공식 앱도 없었다. 같은 환경의 전후 대조나 스킨 회귀 배수로 해석하지 않는다.

r1의 첫 Archive ItemClick→Loaded 뒤 첫 Rendering은 348.307ms, 재방문은 33.342ms였다. 첫 SetContentState는 61.288ms, 그 종료→Loaded는 249.381ms였고 High 최대 86.621ms·100ms 초과 0건이었다. Low 최대 425.659ms는 첫 Archive 전환을 걸쳤고 해당 표본의 프로세스 GC 정지는 0이었다. r2 유휴는 실제 69.368초이며 Escape·캡처 뒤 5초부터 종료 전 5초까지 정확한 UTC 소수를 보존해 계산한 45.2865415초에서 High 최대 0.5158ms였다. r3의 명시적 접근성 조회 한 번은 도구 호출 68ms였고 조회 후 여유 구간을 제외한 46.587611초에서 High 최대 0.7493ms였다. 이 유휴 분석 구간에는 100ms 초과 표본이 없었다. 과거 반복 대기의 비재현은 해결 판정이 아니며 이 조회 한 번은 당시 신원 미상의 외부 UIA 클라이언트를 대체하지 않는다.

r4는 새 프로세스에서 같은 두 순환을 상세 계측한 실제 176.430초다. 첫 Archive ItemClick→첫 Rendering은 357.5624ms, 재방문은 39.3229ms, 첫 SetContentState는 63.3502ms와 그 종료→Loaded는 255.3504ms였다. Flow21의 썸네일 생성·이벤트 연결·호스트 부착·기하 적용 묶음은 53.623ms다. Flow32 `SessionViewChangedSync`의 102.4097ms는 `ViewChanged` 구독자 전체와 후속 트리 동기화의 동기 진입까지 포함하므로 `ThumbnailExplorer.ShowEntries`만의 비용으로 단정하지 않는다. Flow50 `ScrollTreeSync` 64.6698ms 중 기존 `FolderTree.UpdateLayout()` 실제 호출은 61.0695ms, `FindTreeList`와 `ScrollIntoView`는 3.5986ms였다. 레이아웃 호출이 다른 표면의 작업까지 처리할 수 있으므로 트리만의 CPU 비용도 아니다. 먼저 시작한 Expand 흐름은 후속 시퀀스로 대체돼 종료됐으며 await 전체 경과를 UI 점유나 디스크 비용으로 세지 않는다.

r4 상세 버퍼의 drop·flow drop·잘못된 스레드 기록은 0이었다. Flow/operation과 짝 마커별 재현 가능한 계산은 `current-analysis.json`에 두며 중첩·비동기 구간을 합산하지 않는다. Loaded/SizeChanged 관찰자는 기존 핸들러 뒤의 통지 시점만 기록한다. 앱 콜백·100ms 간격 큐 표본은 물리 입력→GPU 표시나 탐색기 완전 준비를 뜻하지 않고 표본 사이의 짧은 정지도 배제하지 못한다. 두 순환·상세 첫/재방문 한 쌍, 캐시·도구·계측·통제하지 못한 외부 활동의 한계가 남는다. r4 정지 후 닫기 요청에서 외부 입력 감지가 한 번 발생했고 새 화면으로 같은 Hardware·문서 없음 상태를 확인한 뒤 정상 종료했다. 입력의 정확한 시점은 알 수 없어 측정 중 간섭 부재를 보증하지 않는다.

코드 정독에서 `ShowEntries`와 보기 전환·선택/초점·스크롤 복원에도 `UpdateLayout` 호출이 확인됐다. 실제 스킨 전 제품 `d87dc7db79a8674fdd2799874c0587523d269c63`에도 `ShowEntries`의 `ActiveItems.UpdateLayout`→`ApplyTileSize`→`RestoreDisplaySelection`, 트리의 `UpdateLayout`/`ScrollIntoView`, 최초 썸네일 생성·부착·기하 경로가 존재했다. 경로 존재는 신규 스킨 원인이나 런타임 비용 동등의 증거가 아니다. 호출 삭제·지연은 선택·초점·논리 스크롤 앵커·이름 변경을 회귀시키거나 비용을 다른 호출로 옮길 수 있다. 기존 Loading/MeasureOverride의 첫 측정 전 셀 치수 적용과 캐시 0.25 수리를 보존한다.

r1–r4 준비 중 도구의 일반 exe 경로 요청은 공식 앱을 열었다. Hardware·문서 없음 확인 후 정상 종료하고 달라진 높이 1080→원래 1010만 복원했으며 업데이트 확인 시각은 보존했다. 이후 `process:` 경로로 Test를 구분했다. r4 종료 후 6파일 manifest로 단계 계측을 원복하고 정상 Test 출력을 다시 빌드해 674소스·34글꼴/라이선스·정상 진입점·진단 코드와 추가 Details 소스 부재를 대조했다. 당시 프로세스는 0, Test 원본 28키는 복원됐고 공식 43키는 확인 시각만 달랐다. 새 정상 출력 UI 실행은 하지 않았다. 이 역사적 `normal-restoration.json`과 설치·보호본은 후속 복원으로 덮지 않았다.

r5/r6는 각각 새 Test 프로세스와 원본 28키 설정에서 Hardware→Settings→Archive→Hardware를 두 순환했다. 최대화 캡처는 두 회차 모두 3413×1392로, r1–r4의 1280×754와 다르다. 측정 중 명시적 UIA 조회·동시 공식 앱·빌드는 없었고 조작 뒤 캡처만 조회했다. r5는 동작을 유지한 채 `ShowEntries` 전체와 내부 세 호출을 분리했고, r6는 단계 복사본에서 그 안의 명시적 `ActiveItems.UpdateLayout();` 한 문장만 생략했다. 다른 레이아웃·치수·선택 호출과 캐시·접근성은 변경하지 않았다. 다음 값의 쌍은 첫 방문/재방문이며 중첩된 경과시간을 합산하지 않는다.

| 회차 | 실제 측정 시간 | ShowEntries 전체 | 명시적 UpdateLayout | RestoreDisplaySelection | Archive ItemClick→첫 Rendering |
|---|---:|---:|---:|---:|---:|
| r5 원본 호출 | 122.4896762초 | 93.0675/12.1801ms | 81.5577/7.4871ms | 1.7792/0.4896ms | 522.5378/225.5612ms |
| r6 단계 생략 | 113.4100811초 | 86.2719/9.4494ms | 생략한 빈 슬롯 | 74.3389/5.601ms | 345.2431/33.6503ms |
| r7 원본 복귀 | 113.3276105초 | 89.8252/7.8126ms | 78.3140/4.0768ms | 1.6836/0.3116ms | 338.3460/32.4574ms |

r6의 생략 슬롯 전후 마커는 0.0018/0.0001ms로 남았지만 호출 비용이 아니라 빈 구간과 기록 비용이다. 선택 복원 구간의 증가와 그 안의 SizeChanged 통지는 비용 이동과 양립하나, 중첩된 실제 `UpdateLayout` 호출을 분리하지 않아 이동량·호출 위치는 미확정이다. 트리의 첫 `UpdateLayout`은 r5 37.9647ms, r6 19.4295ms였고 재방문 짝은 없다. 전체 전환 차이는 `ShowEntries` 차이보다 훨씬 크며, 순차 실행·시간/조작 간격·캐시·백그라운드 활동 차이가 남는다. 단순 삭제가 전체 전환을 개선했다거나 스킨이 원인이라고 귀속하지 않았고 제품 수리로 채택하지 않았다.

r7은 새 Test 프로세스·원본 28키·3413×1392 캡처에서 r5의 원본 호출과 같은 계측·버퍼로 두 순환했다. r6의 조작 간격을 목표로 실제 시각을 기록했으며 실행 요청→측정 시작은 44.724초였다. r5/r6는 실행 요청 시각이 없어 시작 전 대기 동등성을 주장하지 않는다. 측정 중 명시적 UIA·빌드·근거 파일 쓰기·동시 공식 앱 없이 조작 뒤 캡처만 조회했다. 원본 호출 복귀 뒤 전체 전환은 r6와 비슷한 값이므로 r5→r6 차이를 호출 삭제의 효과로 귀속할 수 없다. 추가 회차의 순서·계측·캐시·외부 활동 차이도 남는다.

첫 Archive의 `ScrollTreeSync`는 ItemClick 기준 r5 470.8167–509.5301ms, r6 440.0113–460.5232ms, r7 433.3546–453.7224ms였다. 각 ViewLoaded는 519.4892/342.7749/335.7792ms여서 r6/r7은 Loaded 뒤에 해당 트리 작업을 수행했다. Loaded나 그 뒤 첫 Rendering은 트리 준비 완료가 아니며, 전환 비교에는 이후 트리 구간도 포함해야 한다.

High 큐의 100ms 초과는 r5 31건, r6 32건, r7 31/994건(최대 179.2614ms)으로 모두 송신 당시 최신 ItemClick이 Archive인 구간에 속했다. 해당 표본의 프로세스 GC 정지는 0이지만 전체 회차 GC 정지는 각각 220.177/266.013/235.911ms였다. 모듈 분류를 안정 화면만의 비용으로 해석하거나 우선순위별 중첩 GC를 합산하지 않는다. Rendering 타임스탬프는 8,192개까지 보존돼 r5/r6/r7은 각각 시작 후 88.2899567/89.8696706/88.5698091초 뒤 2,985/2,117/2,188개를 기록하지 못했다. 따라서 Rendering 간격·최대값은 보존된 앞부분의 값이고 전체 회차의 공백을 보증하지 않는다. 별도 전환/상호작용·detail 버퍼의 drop·flow drop·잘못된 스레드는 0이며 `FirstRenderingAfterLoaded`는 Rendering 배열과 별도 기록이다.

r8은 원본 호출을 유지하면서 선택 복원 내부·기존 Loaded 핸들러·ApplyTileSize/SizeChanged의 제한된 구간을 추가 계측했다. 문맥 압축과 커널 초기화로 실제 1,327.9725536초에 한 순환만 마쳐 재방문이 없었고, 전체 통계·정밀 유휴·회귀 비교에는 부적격이다. 공백 전에 끝난 첫 Archive만 제한 관측했으며 짧은 선택/Loaded 핸들러 구간은 전환 후반의 전체 대기를 설명하지 못했다. 3413×1392 기하·39.893초 시작 대기·내부 수치·트리와 Loaded 순서·버퍼 손실·당시 13파일 복원은 [r8 고정 원문](https://github.com/zpstudios/kotu/blob/5f936351e6eefa51e1eaf195b57e780b7da22baa/docs/features/shell/design-library-A427.md#L93-L101)에 보존한다. 소유자 등록 전 호출·개별 컨테이너·MeasureOverride·기타 프레임워크 작업은 이 계측에서 분리되지 않는다.

r9는 원본 호출·내부 계측으로 두 순환을 중단 없이 마쳤고, r10은 ShowEntries의 명시적 `ActiveItems.UpdateLayout();` 한 문장만 단계 전용으로 생략했다. r10은 문맥 압축에 따른 161.956초 공백 뒤에 두 Archive 방문이 모두 있어 전체 유휴·조작 간격·회귀 비교에 부적격이다. 생략 때 긴 호출 위치를 RestoreAnchor의 실제 UpdateLayout으로 좁혔지만 이동량·전체 효과는 확정하지 않았다. r9의 반복 High 대기 29개도 계측 완료 flow와 겹치지 않았다. 조건·개별 수치·버퍼 손실·당시 복원은 [r9/r10 고정 원문](https://github.com/zpstudios/kotu/blob/ce2c537a53ae0da83284377a4611c7ac27c9c1ff/docs/features/shell/design-library-A427.md#L95-L111)과 [고정 근거 입구](https://github.com/zpstudios/kotu/blob/ce2c537a53ae0da83284377a4611c7ac27c9c1ff/docs/history/evidence-index.md#L9)로 회수한다.

이후 실제 실행 순서는 **r12 단계 생략→예약 번호 r11 원본 복귀**다. 고정 r10 입력과 준비된 r11 도구를 덮지 않고, 각각 새 Test 프로세스·원본 28키·3413×1392 화면에서 같은 내부 계측·버퍼로 두 순환을 중단 없이 완료했다. 실제 측정은 123.9802186/125.0237597초, 실행 요청→측정 시작은 42.921/40.006초였다. 최대 조작 간격은 13.458/17.092초, 계획 대비 최대 지연은 22.060/13.594초여서 무중단을 같은 조작 간격으로 해석하지 않는다. 측정 중 명시적 UIA·빌드·근거 파일 쓰기 없이 조작 뒤 캡처만 조회했으며 외부 활동은 통제하지 않았다. 다음 쌍은 각 회차의 첫 방문/재방문이며 중첩된 경과를 합산하지 않는다.

| 관측 구간 | r12 단계 생략 | r11 원본 복귀 |
|---|---:|---:|
| ShowEntries 전체 | 57.9376/9.4226ms | 87.6405/9.7051ms |
| ShowEntries 명시적 UpdateLayout | 빈 슬롯 0.0004/0.0002ms | 73.4010/5.2075ms |
| RestoreDisplaySelection 호출부 | 47.1601/5.8684ms | 2.4538/0.3109ms |
| RestoreAnchor 내부 ScrollIntoView | 19.1933/0.0529ms | 0.5365/0.0480ms |
| RestoreAnchor 내부 실제 UpdateLayout | 26.6687/5.4855ms | 0.1761/0.0695ms |
| Archive ItemClick→ViewLoaded | 309.8352/212.1713ms | 415.2770/32.6139ms |
| Archive ItemClick→첫 Rendering | 312.1195/212.5612ms | 418.1966/32.9353ms |

각 방문은 `RestoreFocusRequested=0`, `AnchorTargetPresent=1`이었다. 생략 때 후속 Anchor의 긴 실제 호출을 다시 관측했지만 빈 슬롯은 레이아웃 비용이 아니고, Anchor 값도 중첩 호출·공유 레이아웃을 포함한 경과다. 첫 전환과 재방문의 전체 시간 차이는 방향도 같지 않으며 시작 대기·조작 간격·계측·캐시·순차 실행 차이가 남는다. 같은 작업의 정확한 이동량·삭제의 전체 효과·스킨 인과를 확정하지 않았고 호출 삭제를 제품 수리로 채택하지 않았다. 첫 트리 scope는 ItemClick 뒤 r12 382.2440–444.3816ms, r11 341.0012–404.9798ms이며 실제 UpdateLayout은 60.9690/63.2349ms였다. r12는 ViewLoaded 뒤, r11은 앞이므로 Loaded와 그 뒤 첫 Rendering은 트리 준비 완료가 아니다. 재방문에는 해당 트리·Loaded 핸들러 flow가 없으며 이를 0비용으로 세지 않는다.

High 큐 100ms 초과는 r12 34/1,087건(최대 243.0449ms), r11 36/1,095건(최대 224.4816ms)이었다. 모두 송신 당시 최신 ItemClick이 Archive였고 해당 표본의 프로세스 GC 정지는 0이었다. 각 송신→수신 구간은 해당 회차의 완료 동기 scope 105/104개와 비동기 포함 전체 완료 flow 134/133개 모두에 겹치지 않았으며 구간 내부 detail 기록도 없었다. 따라서 이번에 이름 붙여 계측한 선택/트리 호출은 반복 대기를 설명하지 못한다. 이는 다른 UI 작업·외부 활동이 없었다는 뜻이 아니며 비동기 경과를 UI 점유로 바꾸거나 외부 UIA 원인으로 귀속하지 않는다.

r12/r11의 상세 flow는 139/137개(완료 134/133개와 통지 5/4개)였고 각 67개 짝 마커와 해시로 연결된 입력 11/10개를 독립 재계산했다. Rendering은 고정 8,192개까지 보존돼 시작 후 88.7230763/88.7728090초에서 끝났고 3,138/3,246개가 누락됐다. 나머지 worker·dispatcher·operation·interaction·detail/flow 손실과 잘못된 스레드 기록은 0이었다. 전체 Rendering 간격·최대값은 알 수 없으며 별도 FirstRenderingAfterLoaded 마커는 이 배열과 다른 기록이다. 원시 Stopwatch 지속시간과 외부 조작 시각을 구분하며 콜백은 물리 입력·GPU 표시·탐색기 완전 준비를 뜻하지 않는다.

시간 기반 추적 준비에서 WPR의 CSwitch·ReadyThread·SampledProfile 이벤트와 세 스택을 확인했다. 초기 프로파일 인수 형식 오류와 비관리자 실행의 `0xc5585011`은 별도 실패 원문으로 보존한다. [Microsoft의 같은 오류 설명](https://learn.microsoft.com/en-us/windows/apps/develop/performance/disk-memory)을 확인한 뒤, 독립 검토한 제한된 관리자 스크립트로 고유 `etw-calibration-r2` 세션을 수집·정상 종료했다. 기존 recording이 없을 때만 시작했고 자기 세션만 저장했으며 KOTU 앱은 사용하지 않았다.

실제 ETL 447,862이벤트에서 교정 프로그램의 7개 마커가 원시 Stopwatch 전후 구간과 PID/native TID에 일치했다. 헤더의 QPC clock type 1·10MHz와 알려진 이벤트/버퍼 손실 0을 ETL 별도 재개방으로 확인했다. 696개 CSwitch·192개 Ready에서 독립 계산한 889개 상태 구간도 판독 결과와 같았다. Busy1/Busy2의 350.0156/350.0052ms 중 Running은 349.6043/348.6988ms, Sleep의 504.3114ms 중 Waiting은 504.17ms였다. Busy의 Unknown 0.0012/0.0222ms는 보존한다. 전체 수집·rundown 시간과 세 phase 시간을 혼동하지 않는다. 이는 교정 프로그램의 시간축·스레드 상태 검증이며 KOTU UI TID 대조·High 원인·ETW 관측 부하의 검증은 아니다.

판독기는 같은 QPC의 상충 상태를 Unknown으로 남기고, 비QPC 시계·알 수 없는 손실·요청 범위가 ETL 밖인 경우 판정을 제한한다. 늦게 전달된 스택은 원인 이벤트 QPC로 보존하며 샘플 수를 시간으로 바꾸지 않는다. 심볼 해석·스택 연결·readying thread의 전체 인과는 미검증이다. 과거 native-stack 덤프도 수집 정지 간섭이 있는 스냅샷이므로 반복 대기의 실행/대기 인과를 대신하지 않는다.

[r13 실패 원문](https://github.com/zpstudios/kotu/blob/1f8f781e68c8afec483d2693cb1d016abbb8691b/docs/features/shell/design-library-A427.md#L121)은 1440×855 기하·장시간 probe·최소화 시각 미상·버퍼 손실·ETL 미생성과 승인창 안내 정정을, [r14 원문](https://github.com/zpstudios/kotu/blob/1f8f781e68c8afec483d2693cb1d016abbb8691b/docs/features/shell/design-library-A427.md#L123)은 관리자 준비 전 취소 오류·앱/probe/WPR 미시작과 과거 실제 명령 대조를 보존한다. r13은 전체 성능 비교에 부적격이고 r14에는 성능 측정값이 없다. 당시 취소 주체·이유는 미확정이다. [r14까지의 복원 근거](https://github.com/zpstudios/kotu/blob/1f8f781e68c8afec483d2693cb1d016abbb8691b/docs/features/shell/design-library-A427.md#L125)에서 r6–r14의 시점별 정상 출력·설정 복원과 그 한계를 회수한다.

12월 4일 사용자는 Microsoft 원격 데스크톱/Windows App으로 보았고 재연결 뒤에도 승인창이 보이지 않았다고 알렸다. r15 요청 전 세션 2는 이미 Disconnected였으며 consent.exe도 세션 2에서 관측됐다. 입력 데스크톱 이름 조회의 접근 거부만으로 실제 승인창 위치를 확정하지 않는다. 09:19:23.6298582(KST) 재연결 이벤트 뒤 기존 요청이 09:19:49.2133180(KST)에 반환됐고 요청→반환의 원시 Stopwatch 경과는 2,777,266.5985ms였다. 새 요청 없이 관리자 wrapper의 ready를 확인했으며 실제 승인창 표시·승인 주체/방법과 r13/r14 실패 원인은 미확정이다. 보안 설정은 바꾸지 않았다. 이 관측과 과거 실패를 연결한 `uac-launch-investigation.json`은 현재 승인 대기가 없음을 구분한다.

r15는 관리자 ready·생존·기한을 확인한 뒤 원본 28키의 새 Test를 시작했다. PID20184·UI native TID23848·1280×754에서 원본 ShowEntries 호출과 기존 계측/버퍼를 유지했고, 파일을 열지 않고 Archive에 먼저 진입·안정화한 뒤 probe를 시작하고 go를 발행했다. probe는 실제 71.8852703초, 별도 WPR의 안정 구간은 원시 QPC 기준 30.0182692초다. High 전체 649개 중 100ms 초과는 0개·최대 37.5855ms였고, 안정 구간에 완전히 포함된 271개도 초과 0개·최대 0.8523ms였다. worker·dispatcher·Rendering·detail/flow 등 probe 손실은 모두 0이었다. 측정 중 operation/interaction/detail 기록은 0으로 첫 전환·재방문 비용은 범위 밖이다. 안정 구간에는 입력·명시적 UIA·빌드·제어 기록 쓰기를 하지 않았으나 외부 활동과 ETW/probe 부하는 통제하지 않았다.

ETL의 2,011,213이벤트·대상 18,780기록에서 QPC type 1·10MHz, 알려진 손실 0, UI TID의 PID 일치 DCStop, 요청 구간의 전체 포괄을 확인했다. 같은 QPC의 상충 그룹 3개 때문에 `TimelineTainted=true`를 유지하며 실행/대기 상태 합계를 검증된 인과 근거로 쓰지 않는다. 전체 Unknown을 이 세 상충만으로 설명하지 않으며 심볼 해석·스택 연결도 미완성이다. 긴 High가 재현되지 않아 그 원인을 ETW로 설명할 지연 구간이 없다. 1280×754는 작은 화면 r2/r3와 유사한 기하이며 3413×1392의 r11/r12와 다르다. 비재현은 과거 해결이나 스킨·CPU·UIA 원인을 확정하지 않는다. 이번에는 gated ready/go와 앱의 시간·스레드 대조를 실제 수행했으며 별도 helper 교정의 성공과 구분한다.

r15의 상태명은 후속 독립 원시 감사에서 별도로 점검했다. 실제 TraceEvent 3.0.7의 `OldThreadState` getter는 payload byte14를 그대로 `System.Diagnostics.ThreadState`로 반환하며 숫자 7의 표시명은 `Unknown`이다. [Microsoft CSwitch의 Thread_V2 규약](https://learn.microsoft.com/en-us/windows/win32/etw/cswitch)은 7을 `DeferredReady`로 정의하므로 [.NET enum 표시명](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.threadstate?view=net-8.0)을 네이티브 의미 검증으로 취급하지 않는다. 실제 이벤트는 v5/28바이트이며 대상 CSwitch 5,054개의 공통 prefix/getter 값 불일치는 0이었지만 v5 전체 스키마 의미를 독립 검증한 것은 아니다. 기존 Unknown 116구간·1.2955ms는 raw7 기반 113구간·1.2761ms와 raw2 기반 3구간·0.0194ms로 경계가 재현됐고, 같은 QPC 세 상충의 0.0350ms는 앞의 113구간에 포함된다. 기존 원문·판독기·taint는 그대로 보존한다. 숫자·공개 네이티브 규약명·라이브러리 표시명을 구분해야 하며 이 차이나 WaitReason27만으로 대기 원인·CPU 간 이벤트 순서를 확정하지 않는다.

r16/r17은 원본 호출·내부 계측·버퍼를 유지하고 측정 전과 Freeze·구독 해제 후에만 기하·트리를 읽었다. r16은 긴 High 비재현, Test 배율 100%의 r17은 첫 Archive 구간에 긴 High를 기록했으나 후반 입력 guard·창 변화 때문에 전체 회귀/배율 비교에 부적격이다. 정확한 기하·순서·첫/재방문 비용·344개 중 긴 High 26개·교집합 0·손실과 가시성 한계는 [r16/r17 고정 관측 원문](https://github.com/zpstudios/kotu/blob/6b8ba1c7442ff0e46cd5fcfab931a454117ac416/docs/features/shell/design-library-A427.md#L131-L137)에 보존한다. [당시 정상 복원](https://github.com/zpstudios/kotu/blob/6b8ba1c7442ff0e46cd5fcfab931a454117ac416/docs/features/shell/design-library-A427.md#L139)은 측정 네 파일씩 보존·14파일 원복·최종 정상 publish·Test 원본 28키/공식 43키와 native 재사용·새 정상 UI 미실행의 경계를 연결한다.

r18은 Test 배율 100%의 새 프로세스에서 Hardware→Settings→Archive 후 약 25초 체류·90초 이하 중단을 계획했다. 실제 원시 Stopwatch는 922.2300938초(10MHz, 10381126191428–10390348492366), UI native TID는 22768이다. 도구가 25.0108초 대기를 보고한 뒤 첫 중단 호출은 node 커널 inactivity reset으로 실행되지 않았다. 제어 복구 후 02:11:46.542Z에 잘못 보낸 Ctrl+Shift+F11이 트리를 숨겼고, 측정 중 hotkey 소스를 읽은 뒤 02:12:05.051Z의 올바른 Ctrl+Shift+F10으로 저장하고 정상 종료했다. 초기 조작 UTC·스크린샷 배열은 커널에서 소실돼 복구 기록에 null로 남겼다. 대기 도구의 보고 시간으로 전체 공백을 설명하거나 미관측 시각·원인을 재구성하지 않는다. 전체 회차는 계획 비교·정밀 유휴·회귀/배율 효과 판정에 부적격이며 ETW는 수집하지 않았다.

첫 Archive ItemClick부터 정확히 30초인 QPC 10381389452864–10381689452864는 각 dispatcher의 보존 앞부분 안에 있다. 완전히 포함된 High 250개 중 20개가 100ms를 넘었고 최대는 227.0443ms, 각 긴 표본의 프로세스 GC 정지는 0이었다. 첫 긴 Seq240(114.97ms)은 완료 flow 71개 중 15개와 양의 시간 교집합이 있고 내부 detail 마커 47개를 포함한다. 나머지 19개는 완료 flow 교집합·내부 마커가 모두 0이다. 원시 정수 시각과 빈 배열을 독립 재계산했다. 이 구간은 후반 잘못된 키보다 앞서지만 첫 전환·캡처를 포함한 고정 초기 관측이며 30초 정밀 유휴나 재방문이 아니다. 중첩 flow를 합산하거나 교집합을 원인으로 확정하지 않으며 외부 활동·계측/캡처 부하·표본 사이 동작은 통제하지 않았다.

r18의 High/Normal 보존은 시작 후 약 229.965초, Low는 약 230.409초에서 끝난다. 각 2,048개 용량을 넘은 누락은 6,240/6,240/6,236개이고 worker는 6,268개, Rendering은 29,322콜백 중 21,130개가 누락됐다. 보존된 High의 긴 표본 28개·최대값을 922초 전체 통계로 쓰지 않는다. operation/interaction/detail/flow의 손실 0도 다른 버퍼를 복원하지 못한다. 두 경계의 native client 2560×1463·DPI192·XamlRoot 1280×731.5/raster 2·Root 2560×1463/상대 배율 0.5는 같지만 중간 불변의 증거가 아니다. 종료 후 트리 131항목·자식 78개는 숨겨진 조상을 가진 보존 트리이므로 보이는 Archive를 검증한 결과가 아니다. native 좌표·XAML 단위·캡처 픽셀은 구분한다. 원문·분석·실패 범위는 `geometry-r18-final-review.json`에서 한계부 통과·차단 0으로 검토됐다.

r18 측정 앱/Core DLL·PDB 네 파일을 보존했고 정상 종료 후 `app.uiScale` 100→0과 `window.maximized` true→false만 원복해 원본 Test 28키로 되돌렸다. 기록된 공식 43키 해시·양쪽 시작 오류 로그 부재는 유지됐다. 14파일 단계 소스는 복원 후 674소스를 다시 대조했으며 r19 즉시 준비를 위해 중간 정상 publish만 생략했다. 이는 그 시점의 검수 출력이 정상이라는 뜻이 아니다.

r19의 label/RunId는 `a439-etw-geometry-r19`이며 15파일 계측 단계·출력으로 준비했다. r18의 원본 호출·내부 계측·버퍼에 단발 75초 DispatcherQueueTimer를 추가했다. 타이머 생성·구독·arm은 측정 전에, 시작은 Session.Start 직전에 수행하고 tick 한 번의 원시 QPC/UTC를 남긴 뒤 기존 `Stop("deadline-stop-75s")`으로 Freeze·저장하도록 준비했다. 세션 identity guard와 수동 Stop·setup 실패·OnClosed의 정지/구독 해제를 검토했고 직렬화 메타데이터에는 session/window/timer 참조를 넣지 않는다. 측정 중 반복 poll·트리/layout·파일 관측을 추가하지 않았다. UI가 막히면 tick이 늦어질 수 있어 75초는 강제 시간 상한이 아니며 이 타이머 자체도 r18과 다른 계측 조건이다.

r19는 당시 HEAD `6b8ba1c7442ff0e46cd5fcfab931a454117ac416`를 명시한 빌드 1회·경고/오류 0, root 674소스·유일 override·34글꼴/라이선스·PDB 14개 소스 체크섬·Test 진입점/배포 식별 검사를 통과했다. `etw-geometry-r19-independent-review.json`은 준비 범위를 한계부 통과·차단 0으로 확인했다. 계획은 Archive를 먼저 열어 가시 상태를 확인한 뒤 측정하므로 첫 전환·재방문 비용은 범위 밖이다. 시작/수동 중단은 모두 Ctrl+Shift+F10이다. 그 회차에서는 실제 타이머 전달·예외 경로·직렬화·자동 저장과 UI/기하/가시 트리·ETW 수집이 미검증으로 남았다.

인수 뒤 새 사전 관측에서 앱·consent·wrapper 0, default/r15/r19 WPR 비기록과 원본 설정을 확인했다. 12월 4일 11:55:05.623(KST)의 새 r19 관리자 요청은 11:57:08.089에 취소 오류로 반환됐고 원시 QPC 경과는 122461.0574ms였다. 중간에 session2의 consent.exe를 관측했으나 실제 승인창 표시·취소 주체/이유는 미확정이다. ready·수집 폴더·측정 원문이 없고 Test 앱·probe·WPR은 시작하지 않았다. 만료된 요청을 재사용하거나 오류 문구를 사용자 조작의 증거로 해석하지 않는다.

정확한 15파일 manifest의 CheckOnly→Restore 뒤 `edc98b1221de2e578748e9a01e29611b0f35ace6`를 명시해 정상 Test 출력을 publish했다. 674소스·34글꼴/라이선스·정상 Program.Main·Test/Standalone 식별·진단 타입/추가 partial/PDB 문서 부재·PE/PDB GUID를 대조했고 빌드 경고/오류는 없었다. 측정이 없어 r19 측정 바이너리 보존본은 만들지 않았고 준비 빌드의 해시·도구·검토 근거는 보존했다. Test 원본 28키·공식 43키·양쪽 시작 오류 로그 부재와 앱/consent/wrapper 0·WPR 비기록을 재확인했다. 새 정상 UI 실행과 전체 native 재빌드는 하지 않았다. `etw-geometry-r19-outcome.json`·`normal-restoration-r19.json`은 이 실패·복원을 연결하며 이전 `geometry-r18-r19-outcome.json`은 준비 당시 관측으로 보존한다.

새 `etl-reader-r19/`는 기존 TraceEvent 3.0.7을 재사용해 빌드 경고/오류 0·합성 검사 19개·준비 독립 검토를 통과했다. 원본 ETL은 읽기 전용으로 잠그고 전후 해시를 비교하며, 고유 출력 폴더의 명시적 ETLX만 만든다. 원시 QPC/payload와 라이브러리가 해석·보정한 PID/TID를 구분하고, 두 읽기 경로에서 전체 필드가 각각 하나씩 일치할 때만 라이브러리 스택을 연결한다. 원시 물리 헤더를 직접 읽은 결과나 독립적인 스택 상관 검증으로 부르지 않는다. 심볼 다운로드·해석을 요청하지 않았으며 실행/대기 시간 합계도 만들지 않는다.

기존 r15의 실제 읽기는 원본 해시를 유지하고 2,011,213이벤트·QPC 10MHz·알려진 손실 0·요청 구간 포괄을 확인했다. 구간 내 대상 8,085행은 CSwitch 4,966·Ready 2,404·Sample 715로 기존 판독과 같았다. 전체 필드가 유일하게 일치한 것은 CSwitch 4개이고 8,081개에는 스택을 붙이지 않았다. 네 이벤트와 총 44프레임의 주소·모듈·offset·기록명은 기존 ETLX를 독립 재개방해 재대조했으며 모두 이름 미해결 상태다. 이 네 이벤트도 대상의 switch-out과 다른 incoming thread를 함께 담으므로 KOTU의 blocking stack이라고 부르지 않는다. 보존된 불일치 예시 20개는 모두 PID가, 그중 7개는 TID도 달랐지만 전체 불일치의 원인을 이 표본으로 일반화하지 않는다.

원시 thread/process 수명은 DCStop만 확인돼 양 경계가 명시적으로 닫히지 않았고 같은 QPC의 기존 세 상충도 유지됐다. ETLX 변환 로그에는 경고 156개(이미지 크기 121·스택 대상 이벤트 미발견 19·종료된 thread의 end 15·process start 이전 이벤트 1)가 있으며, 스택 미발견 중 PID20184는 8개다. 헤더 손실 0이나 새 summary의 `ConversionTainted=false`는 코드가 검사한 손실·시계 조건에 한정되며 스택 완전성·경고 부재를 뜻하지 않는다. 전체 `TimelineTainted=true`와 인과 미확정을 유지한다. r15에는 긴 High가 없으므로 이번 읽기도 과거 지연의 원인을 설명하지 않는다. [TraceEvent v3.0.7 소스](https://github.com/microsoft/perfview/blob/v3.0.7/src/TraceEvent/TraceLog.cs#L1025-L1060) 정독에서 Ready의 누락 TID는 이미 연결된 CallStack의 Thread로 보충됨을 확인했다. 이를 같은 스택의 독립 검증에 쓰면 순환 검증이다. [스택 후보 선택](https://github.com/microsoft/perfview/blob/v3.0.7/src/TraceEvent/TraceLog.cs#L4033-L4101)도 QPC·TID/CPU 선호와 동률 처리에 의존하므로 원시 헤더·StackWalk/StackRef의 대상 시각·PID/TID·CPU·프레임/키 수명과 모든 후보를 별도로 대조해야 한다. 공개 dispatch hook은 보정 이후이며 현재 getter를 보정 전 native callback 헤더로 대신할 수 없다. 당시 별도 OpenTrace/ProcessTrace 수집기의 설계·구현·독립 검토를 다음 단계로 정했으며, -1 와일드카드나 PID/TID 조건 삭제는 채택하지 않았다.

별도 `etl-native-reader-r20/`는 TraceEvent를 거치지 않고 `OpenTraceW`/`ProcessTrace`의 EVENT_RECORD·raw timestamp 모드로 Windows가 전달한 callback 헤더·payload·확장 데이터를 복사한다. 이것도 디스크 물리 헤더와는 다르다. 빌드 경고/오류 0·합성 검사 28개·managed ABI 크기/오프셋 37개와 준비 독립 검토를 통과했다. 설치된 native 컴파일러/SDK가 없어 C/C++ sizeof/offsetof 실행은 하지 않았다. 첫 pass에서 payload의 대상 TID와 반열린 정수 QPC 구간으로 시각을 선정하고 두 번째 pass에서 그 시각의 모든 provider·스레드·CPU 후보를 보존한다. 순서가 아니라 대상 fingerprint의 중복 개수로 두 읽기를 대조하고 전체 trace의 스택·키·수명 기록을 남긴다. 출력 한도 초과·callback 오류는 실패로 남기며 조용히 누락하지 않는다.

기존 r15 실제 실행은 원본 읽기 잠금과 전후 동일 해시를 유지했다. 두 pass 모두 2,011,213이벤트·172버퍼·native 반환 0, QPC clock 1·10MHz와 알려진 손실 0을 확인했고 원시 시각 범위는 기존 판독과 같았다. 대상은 CSwitch 4,966·Ready 2,404·Sample 715로 합 8,085개, 고유 QPC는 8,082개이며 그 시각의 모든 후보는 8,243개다. 전체 스택 944,662개·수명 5,797개·loss/header 21개를 보존했다. 대상 선정의 미확정 prefix는 0이지만 ProcessDefunct v5 수명 projection 112개는 unknown이며 전체 버전 스키마 검증이 아니다. 전체 읽기에서 native `Size`가 80보다 작은 1,188,339건을 집계했고 저장한 각 헤더의 Size도 그대로 유지했다. 이 필드를 고정 callback 구조체의 메모리 길이로 해석하지 않는다. 실제 출력 독립 검토는 입력·출력 해시, 보존 행·payload·스택 10,967,480프레임을 스트리밍 대조해 한계부 통과·차단 0으로 판정했다. 관측 스택은 모두 StackWalk v2라 StackRef/키 수명 동작은 시험되지 않았다. 원시 스택 10,455개가 선정 QPC 5,807개를 가리키지만 이는 귀속 증명이 아니다.

native provider를 direct 판독의 classic TaskGuid와 명시적으로 대응하고 QPC·CPU·opcode/version·포인터폭·classic 여부·전체 payload를 대조하면 8,085개가 각각 유일한 후보이며 누락/복수 후보는 0이다. 이는 모든 헤더 필드의 동일성이나 스택 귀속 증명이 아니다. 대상 native PID/TID는 모두 `0xFFFFFFFF`이고 direct의 CSwitch/Sample TID는 각각 incoming/sample payload TID와 일치한다. Ready의 direct TID는 여전히 −1이며 awakened payload TID를 emitter로 쓰지 않는다. direct PID는 CSwitch 네 개만 미기록 값과 다르고 나머지는 −1이다. native ID/Task는 모두 0이지만 direct ID는 65535, Task는 CSwitch 2·Sample 11·Ready 0이므로 원시 값과 parser 표기를 구분한다. 이 native 수집 단계는 스택을 한 개도 연결하지 않았으며 ETLX 저장 헤더/getter·PID 수명 보충·스택/키 수명·같은 QPC의 모든 후보 대조를 후속으로 남겼다. 기존 세 상충·수명 양 경계 미검증·변환 경고와 `TimelineTainted=true`, r15 긴 High 비재현을 유지한다.

별도 `etl-correlation-r20/`는 기존 입력을 읽기 전용으로 잠그고 41합성 검사·준비 독립 검토 뒤 r15를 판독했다. 전체 2,011,213이벤트 중 선정 QPC의 8,243개에 대해 실제 ETLX 파일 위치의 104바이트 저장 prefix와 전체 payload가 getter 이전 메모리와 일치했다. getter·스택 조회 뒤에도 prefix는 불변이었다. native/direct/ETLX의 8,085개 대상은 각각 유일한 후보지만 이것을 독립 스택 귀속으로 승격하지 않는다. native→ETLX 저장 헤더 차이는 CSwitch 4,966·Sample 715개의 TID와 CSwitch 네 개의 PID뿐이다. 저장 PID/TID는 direct 값과 모두 일치했다. direct와 ETLX getter의 전체 identity를 대조하면 PID만 다른 5,677개·PID와 TID가 다른 Ready 2,404개·전체 일치 네 개이며 나머지 필드 차이는 0이다. 따라서 이전 8,081개 미결합의 표현 불일치를 getter PID 보충으로 좁혔고 UI 지연 원인을 밝힌 것은 아니다.

실제 DLL의 정보 버전은 `3.0.7+3519e74ad450261cf93be581927dc85eebaf57b1`이며 Ready `ProcessID` override가 참고한 v3.0.7 태그 소스에는 없다. 광고된 커밋은 공개 PerfView 저장소 조회에서 회수하지 못했으므로 버전 이름으로 전체 소스 동등성을 주장하지 않는다. 실제 IL에서 Ready의 누락 PID는 `ThreadIDToProcessID(ThreadID,QPC)`로 보충되며 그 ThreadID는 이미 연결된 CallStack의 Thread에서 올 수 있음을 확인했다. CSwitch/Sample PID 매핑과 Ready의 스택 의존 입력을 구분한다. 기존 출력의 unknown override 표기는 보존하고 별도 binary audit로 출처를 보완했다. 외부 소스 링크도 웹 표시 줄번호 대신 실제 원문 위치로 정정했다.

전체 원시 스택·수명을 다시 읽고 선정 QPC를 가리키는 10,455스택을 모든 같은 QPC 후보와 대조했다. 주소 배열 일치는 기존 라이브러리 연결과의 일관성일 뿐 독립 귀속이 아니다. 대상 thread/process는 각각 DCStop 한 건뿐이므로 양 수명 경계는 여전히 미검증이다. 독립 연결 0·전체 버전 의미 미검증·StackRef/키 표본 부재·변환 경고·기존 taint와 r15 긴 High 비재현을 유지한다. 입력 해시는 모두 불변이며 새 ETW/UI 측정이나 심볼 해석·시간 합계는 수행하지 않았다.

r19 판독기 문서 커밋 `d980f640dea934e92bd36db9f0ceedaa2d55218a`의 당시 build·release가 성공했고 실제 build 로그의 8개 시험 묶음 합계는 1,634 통과다. release는 기존 v0.442.0 태그 때문에 제품 시험/publish를 건너뛰었으며 공개 릴리스는 바뀌지 않았다. 이 판독기 기록은 조사·도구·복원 상태이며 제품 동작·버전·웹 제품 설명·릴리스 노트에 영향이 없다. [다음 행동](../../HANDOVER.md)과 [원문·고정 도구·복원·CI 근거](../../history/evidence-index.md#a439-interaction-current)를 따른다.

#### r21 자동 저장과 실제 ETL 포괄

r21은 `d687a310f70d150a71579d9fb9c4acd42ffb4825`의 별도 Test 단계에서 고유 label/config를 사용했다. r19와 label/config 경로를 정규화한 15개 계측 소스 해시가 같고, 준비 빌드 1회·경고/오류 0·독립 준비 검토 차단 0을 확인했다. 관리자 ready 뒤 Test 100%·최대화·보이는 Archive에서 시작했다. F10이 probe 시작과 함께 context menu도 표시해 go 전에 Escape로 닫고 캡처했다. go 전 제어 파일 작업도 있으므로 전체 회차를 정밀 유휴로 부르지 않는다. go 뒤 저장 확인까지 담당자의 입력·캡처·UIA·빌드·근거 파일 작업은 없었으며 wrapper의 수집·종료 기록 자체와 구분한다. 첫 전환·재방문 비용은 범위 밖이다.

실제 probe는 원시 QPC `10537567334732–10538317352088`/10MHz의 **75,001.7356ms**였고 `deadline-stop-75s`로 저장됐다. 타이머의 단일 delivered tick·현재 세션 일치·정지/구독 해제 성공과 오류 필드 null, Freeze 뒤 순수 메타데이터 직렬화를 확인했다. Fired는 명목 Deadline보다 **437tick(0.0437ms) 앞섰다**. 명목 시각은 timer.Start 전에 계산되므로 이를 정확한 75초 전달이나 강제 시간 상한으로 바꾸지 않는다. arm→Start 반환→probe 시작→fire→Freeze→disarm→후경계의 실제 정수 순서는 성립했다. 예외 경로·다른 부하의 timer 전달을 모두 검증한 결과는 아니다.

High/Normal은 각각 670개 완료, Low는 669개 완료와 종료 시 미완료 한 개였다. 각 우선순위의 pending 중 송신 생략은 8회이며 버퍼 손실이나 완료 지연으로 세지 않는다. worker 678개·Rendering 2,366개를 보존했고 worker/dispatcher/Rendering/operation/interaction/detail/flow 손실·잘못된 스레드 기록은 0, worker 오류는 null이었다. High 670개 중 100ms 초과는 **7개·최대 241.0543ms**이며 각 긴 표본의 프로세스 GC 정지는 0이다. 전체 회차 GC 정지 21.764ms와 구분한다. 모든 긴 High의 송신·수신은 시작 후 0.102–19.752초 범위이며, context menu/Escape·캡처·제어 작업을 그 원인으로 단정하지 않는다. operation·interaction·detail/flow는 0이므로 이름 붙인 전환 비용으로도 귀속하지 않는다.

별도 WPR 안정 구간은 QPC `10537838639445–10538138919187`의 **30,027.9742ms**였다. 완전히 포함된 High 271개는 100ms 초과 0·최대 3.7434ms다. 기존 고정 판독기로 전체 ETL 2,280,815이벤트를 읽고 QPC clock 1·10MHz·알려진 손실 0·decoded 순서 역전 0과 안정 구간 전체 포괄을 확인했다. 실제 ETL 포괄은 `10537835385891–10538369160965`이며 **긴 High 7개 모두 그 시작 전으로 교집합은 0**이다. 안정 구간뿐 아니라 ETL에 완전히 포함된 High 435개에도 긴 표본은 없었다. 따라서 이 ETL의 스택으로 그 일곱 지연을 설명할 수 없으며 비재현은 해결 판정이 아니다.

실측 중 별도 live PID 관측은 보존하지 못했다. 원문 UI native TID2264에 대해 명시적인 PID0 탐색 읽기에서 DCStop의 PID20048을 회수한 뒤 그 PID로 별도 정식 읽기를 수행했다. 대상 thread DCStop 한 건과 `KOTU.exe` process DCStop 한 건은 ID 연결 근거지만 수명 양 경계를 닫지 못한다. 탐색용 PID0을 검증 대상이나 유효한 timeline으로 쓰지 않는다. r21 판독기의 `TimelineTainted=false`는 해당 시계·손실·순서·ID·같은 QPC 검사 범위에 한정된다. 이전 r15의 상충·taint·변환 경고, raw7/네이티브 규약/TraceEvent 표시명과 실제 DLL/태그 차이의 한계는 그대로다. 독립 스택 귀속·전체 버전 의미·실행/대기 인과를 새로 입증하지 않았다. 입력 ETL은 읽기 잠금과 전후 해시가 일치했다.

양 경계는 native client 2560×1463·DPI192, XamlRoot 1280×731.5/raster 2, Root 2560×1463/상대 배율 0.5·Test 100%가 같았다. 트리는 조상까지 가시·131항목·자식 78개·캐시 0.25/인덱스 0–77·가시 0–62로 같고 순회 오류·한도 도달은 없었다. 경계의 일치는 중간 불변이나 캡처 픽셀과 native/XAML 단위의 동일성 증명이 아니다. 정상 종료 후 측정 DLL/PDB 네 파일을 보존하고 정확한 15파일 CheckOnly→Restore와 정상 Test publish 1회·경고/오류 0, 674소스·34글꼴/라이선스·정상 진입점/배포 식별·진단 코드/PDB 문서 부재·PE/PDB GUID를 검증했다. Test 원본 28키는 정확히 복원됐고 공식 43키·오류 로그 부재는 유지됐다. 정상 출력 UI는 새로 실행하지 않았으며 기존 공식 설치·보호 자료는 불변이다. 수치·타이머 순서·포괄 대조는 `etw-geometry-r21-analysis.json`, 수집·준비·복원 경로는 [공유 근거](../../history/evidence-index.md#a439-interaction-current), 바뀐 다음 측정 조건은 [HANDOVER](../../HANDOVER.md)를 따른다.

#### r22 선행 File 녹화와 손실에 따른 해석 제한

r22는 제품 변경 없이 `9877bd43adefd0d95c2407c7a8f69c7f7a238cf5`의 별도 Test stage에서 준비·독립 검토를 거쳤다. 고유 wrapper가 CPU.Verbose와 marker를 **File 모드로 시작하고 recording을 확인한 뒤 ready**를 공개했으며 그 뒤 앱을 생성했다. 준비의 profiledetails는 CPU system/event 각각 1024KB×20, marker 정의는 64KB×8이었지만 실제 시작 직후 collector 상태는 각각 **1024/1024/64KB·24 buffers**였다. 이 초기 상태의 손실 0을 최종 손실 0으로 사용하지 않는다. go 뒤 30초 동안 wrapper 자체 poll/read/write도 없고, 이후 자동 저장·정상 종료 확인과 별도 stop nonce까지 녹화를 유지했다. 저장 ETL은 2,228,224,000바이트다. File I/O·계측·외부 활동의 부하는 통제되지 않았으며 이를 손실 원인으로 확정하지 않는다.

probe QPC `10593268709257–10594018855786`/10MHz는 **75,014.6529ms**이고 `deadline-stop-75s`로 저장됐다. 단일 tick·현재 세션 일치·Stop/구독 해제 성공·오류 null과 arm→Start 반환→probe→fire→Freeze→disarm→후경계 순서를 확인했다. Fired는 명목 deadline보다 **137,078tick(13.7078ms) 늦었으며** 강제 시간 상한은 아니다. High/Normal/Low 완료는 663/663/662, 종료 시 pending·rejected·버퍼 drop은 0, pending 중 송신 생략은 14/14/15로 구분한다. worker·Rendering·operation·interaction·detail/flow drop과 잘못된 스레드 기록은 0이고 worker 오류는 null이다. High의 100ms 초과는 **10개·최대 295.0889ms**, 각 긴 표본의 GC 정지는 0이며 전체 프로세스 GC 정지 29.683ms와 다르다. 긴 표본의 송신·수신은 probe 시작 후 0.214–21.350초, 모두 go 전이다. 이 구간에는 F10 context menu·Escape·캡처·제어 파일 작업이 있어 정밀 유휴나 특정 전환 비용으로 귀속하지 않는다.

stable QPC `10593493489521–10593793718581`는 **30,022.906ms**다. 완전히 포함된 High 271개는 긴 표본 0·최대 0.6925ms다. go 게시 직전 기록부터 첫 사후 작업까지 약 112초 동안 담당자는 clock 대기·대화만 했다고 기록했고, 실제 정수 경계는 stable을 포함한다. 무입력·무캡처·무UIA·무빌드·무근거 파일 작업과 ETW 자체 쓰기를 구분한다. 안정 구간의 비재현을 전체 회차의 해결로 세지 않는다.

별도 live 관측의 PID19232·실행 경로·시작 FILETIME 문자열을 보존했고 UI native TID는 29184다. reader의 `KOTU.exe` Process/Start·Stop과 대상 Thread/Start·Stop은 각각 한 건이다. WPR 시작 성공→ready→process/thread Start→live PID 관측→probe→thread/process Stop→process 부재 확인→소유 WPR stop 순서를 raw QPC로 대조했다. 이는 수명 양 경계 레코드의 관측이며 손실 없는 전체 수명 이력이나 독립 native header 증명은 아니다.

새 reader는 22,302,830 decoded 이벤트·381,122 exported 행을 읽었다. QPC clock 1·10MHz·decoded 역전 0, 시간 범위 `10592154932655–10595243562858` 안에 **긴 High 10개 모두** 들어온다. 그러나 최종 **EventsLost 12,358, explicit loss 0**이며 중첩 가능한 지표를 합산하지 않는다. 손실 위치는 불명이고 same-QPC 변경 125개·상충 125그룹도 있어 **timeline 전체가 tainted**다. 시간 범위 포함은 완전한 이벤트 포괄과 다르며 상태별 기간 합계·독립 스택 귀속·지연 인과를 도출하지 않는다. r15의 taint·변환 경고, raw7/네이티브 규약/TraceEvent 표시명·실제 DLL/태그 소스·전체 버전과 키 귀속의 기존 한계도 유지한다.

기존 reader는 이벤트 내보내기 뒤 마지막 `File.ReadAllBytes` 해시에서 2GiB 배열 제한으로 실패해 summary를 만들지 못했다. 실패 원문과 230,296,086바이트 event 출력을 보존하고, 별도 사본의 Hash 메서드만 `File.OpenRead`/스트림 SHA256으로 바꿨다. 빌드 경고/오류 0·기존 10시험·실제 2.2GB compiled hash·독립 검토 뒤 새 prefix로 재판독했으며 event 출력은 이전과 바이트/해시가 같다. 판독·reducer·귀속 로직을 바꾼 것이 아니고 손실/상충을 해제하지 않는다. 두 판독과 분석의 입력 읽기 잠금·전후 해시가 일치한다.

가시 Archive 양 경계는 native2560×1463/DPI192, XamlRoot1280×731.5/raster2, Root2560×1463/상대 배율0.5·Test100%, tree131항목/자식78/cache0.25·캐시0–77/가시0–62로 같다. 중간 불변은 미입증이다. 정상 종료 후 측정 DLL/PDB 네 파일 보존, 정확15파일 CheckOnly→Restore, 정상 Test publish 1회·경고/오류0·674소스·34글꼴/라이선스·normal Main/Test 식별·진단형/PDB 문서 부재·PE/PDB 일치를 확인했다. Test28키는 정확 복원, 공식43키·시작 오류 로그 부재는 유지했고 정상 출력 UI는 새로 실행하지 않았다. 기존 공식 설치·보호 자료는 보존한다. 수치 정본은 `etw-geometry-r22-analysis.json`, 원문·실패·검토·복원은 [공유 근거](../../history/evidence-index.md#a439-interaction-current), 다음 안전 수집 조건은 [HANDOVER](../../HANDOVER.md)다.

#### r23 현재 소스 준비·수집 미시작·정상 복원

12월 11일 사용자가 다음 작업 1번으로 A439를 재선택했다. v0.442.3의 `d2efbb8888994c4fa2a1aa20ff5cbcf6d42f27df` 작업 트리에서 943입력을 새 stage에 고정하고 기존11·추가4의 15파일에만 계측을 이식했다. 추가 probe4개는 label/config/output root를 정규화하면 r22와 같으며 기존75초 단일 타이머·버퍼·원본 호출·캐시0.25를 유지했다. 계측 publish·PE/PDB14소스·정상 진입점/Test 식별, 59순수시험과 독립 검토를 통과했다. 현재 제품 소스는 과거 버전과 다르며 전환경 동등이나 성능 전후 대조가 아니다.

수집 준비는 kernel1024KB×64와 marker64KB×24, ProcessThread/Loader/CSwitch/ReadyThread/SampledProfile 및 세 stack의 custom File profile이다. readonly profiledetails가 설정을 확인했으나 **실제 collector·ETL은 관측하지 않았다**. CLR runtime/rundown metadata와 RPC·Win32k 이벤트를 제외했으므로 독립 스택·인과 입증이 아닌 scheduler/raw-stack 유효성부터 판정하는 조건이다. 새 target은 ETW ready 뒤 생성하고 Hardware→Settings→Archive 첫 방문→Hardware→Archive 재방문을 계획했다. sky 입력/캡처는 UTC 호출 경계, F10 직전 한 번의 외부 QPC는 도구 지연을 포함한 보수적 하한이며 앱 내부 원시 QPC와 임의 변환하지 않는다. 늦은 go는 stable만 건너뛰고 실제 조작 근거를 보존한다. 75초 timer와 180초 soft limit는 강제 시간 상한이 아니다.

별도 준비 Test PID19736에서 12월 11일 17:21–17:22 KST에 Settings의 현재 Windows200% 표시와 Test100%·최대화를 관측했다. Settings에서 배율을 정하고 Hardware로 돌아왔으며 Archive·F10/probe는 시작하지 않았다. 이후 Alt+F4로 정상 종료했다. OS 배율·해상도는 변경하지 않았다. 과거 DPI192/native2560×1463은 r22 관측값이며 다음 수집의 강제 조건이 아니다. 실제 DPI·기하는 매번 관측하고 차이가 있으면 비교 조건을 분리한다.

이후 관리자 요청이 `Start-Process: 사용자가 작업을 취소했습니다.` 오류로 끝나 wrapper가 시작되지 않았다. 17:26 KST 재조회에서 KOTU·consent 프로세스0, default WPR 비기록, capture/ready/probe 결과 부재를 확인했다. 직접 취소와 시간 만료 등 **취소 원인·주체는 미확정**이며 자동 재요청하지 않았다. **새 ETW·probe·지연 실측은 모두0**으로, r22 손실이나 조작 지연이 개선됐다는 근거는 없다. 재개 조건과 다음 행동은 [HANDOVER](../../HANDOVER.md)를 따른다.

준비 DLL/PDB 네 파일을 `r23/measured-app/`에 보존했으나 폴더명은 기존 helper 관례일 뿐 실제 측정본이 아니다. 정확15파일 원복·정상 Test publish를 마쳤고 계측/정상 publish 각각 컴파일 경고·오류0, 정상 진입점/Test 식별·진단형/PDB 문서 부재·PE/PDB10소스와 943입력 일치를 검증했다. 943입력 대조는 후속 문서 갱신 전 빌드·복원 완료 시점이다. Test28키 원문을 바이트 복원했고 이번 fresh 공식43키는 불변이다. 복원 후 정상 UI는 새로 실행하지 않았다. 제품 변경 없이 v0.442.3을 유지하며 r23 stage·실패·준비·복원 자료와 r22 이하 고유 근거를 보존한다. [r23 근거](../../history/evidence-index.md#a439-interaction-r23)는 실제 수집과 준비 검증을 구분하며 웹 제품 설명·릴리스·기존 완료 결과에 영향이 없다.

<a id="a446"></a>
### A446 KOTU Fit 조사와 주 글꼴 복원 판단

2026-11-30 사용자는 주 글꼴이 이전과 달라 보인다고 제보하면서 기억이 잘못됐을 가능성도 열어 두고 과거 글꼴 확인과 복원을 요청했다. 스킨 직전 `f74a289`의 선언뿐 아니라 실제 화면별 유효 글꼴·설정·동봉 자산과 현재를 대조한다. 버튼·메뉴 조작부, 일반 파일명·트리·정보 텍스트, 문서 콘텐츠의 역할을 구분하며 다른 역할을 한 글꼴로 덮지 않는다. 조사로 확인한 차이만 복원하고 기존 크기·간격·강조·문서별 글꼴 선택은 보존한다. [진행·남은 판단](../../REQUIREMENTS.md#open-work) · [원요구](../../history/requirements-completed-index.md#a446)

2026-12-01 사용자는 설정 제목과 일반 글씨, 메뉴의 모듈 이름을 구체적으로 지적하며 변경 시점이 스킨보다 앞설 수 있다고 정정했다. 공통 UI 글자를 이전 Windows 기본 글꼴로 복원하는 선택 뒤, KOTU Fit의 목적과 성능을 더 조사한 후 결정하겠다고 보류했다. 아래 조사는 제품 글꼴·버전을 v0.441.1로 유지한 상태에서 진행했다. 스킨 직전만 비교해 글꼴 차이가 없다고 끝내지 않는다.

조사 보고 뒤 사용자는 편집기를 제외한 전체 UI를 KOTU Fit 또는 Windows 기본 글꼴로 통일하는 두 안을 검토했다. 아이콘과 모듈 이름의 통일감에 대한 우려를 남긴 뒤 “일단 Windows 기본으로 회귀하는걸로 가보자.”고 선택했다. 이 결정으로 조사 중의 보류를 해제한다. Windows 기본은 언어별 `FontFamily.XamlAutoFontFamily`를 사용하며 아이콘용 글꼴과 문서 자체의 글꼴을 구분한다. 활성 UI의 공통 리소스 외 별도 글꼴 경로까지 확인하고, 줄높이·폭 변화에 따른 밀도와 잘림을 검수한다. 기존 성능 조사와 A439의 남은 지연 한계는 유지한다.

편집기 제외 범위를 확인하자 사용자는 본문 글꼴 선택 기능이 있으면 본문을 제외하고, 없으면 본문까지 Windows 기본으로 통일하도록 지시했다. 변경 전 v0.441.1의 TextBox·Monaco 본문은 Consolas 고정이며 사용자 글꼴 종류 선택기는 없었다. 따라서 편집 본문과 앱이 지정하는 평문 표시도 변경 대상이다. 가져온 PDF/HWP/Office/HTML 등 문서 자체의 서식과 아이콘 글리프는 유지하며, 기존 인쇄·편집 장식의 고정폭 전제는 새 기본 글꼴에서도 내용이 잘리거나 위치가 어긋나지 않도록 검증한다.

조사 당시 v0.441.1과 스킨 직전 v0.432.2의 공통 조작부 선언은 모두 `KOTU Fit, Segoe UI`이며 thinControls=true는 `Segoe UI Semilight, Segoe UI`였다. KotuFit·KotuIcons·KotuIconsThin의 Git blob도 같았다. 실제 도입은 더 이르다. v0.431.4(`7f21fc4db6a3c92eeb43eb1ffeea8c0f8e695733`)의 A424는 문서·이미지·영상의 네 화면 맞춤 메뉴에서 글자와 아이콘의 획·모서리 모양을 맞추려 했다. 같은 버전의 PDF/HWP 용지 경계는 별도 변경이다. v0.432.0(`ab2352f60b60cd9464296f1ac7363f9f27a10413`)의 A425는 공통 버튼·메뉴·설정 제목·모듈 이름·쪽수·재생 시간·하드웨어 그래프 문자까지 기하체를 확대하고 얇은 선 선택을 제공했다. 이 버전의 아이콘·배치 변경까지 글꼴 한 가지의 효과로 묶지 않는다.

동봉 TTF는 13,076바이트, 114 glyph 중 문자 매핑 113개다. 출력 가능한 ASCII 95개와 기호 18개를 지원하며 한글 음절은 없다. 별도 굵은 글꼴·가변 축·glyph instruction은 없고, 단일 Normal face다. 이는 바이너리/`GlyphTypeface` 검사이며 실제 WinUI의 문자별 fallback face나 읽기 품질·지연을 측정한 결과가 아니다. 지원하지 않는 문자는 대체 글꼴 대상이고, XAML에 굵기 600을 요청했다는 사실을 독립된 굵은 face 보유로 해석하지 않는다. 설정의 일반 설명문·파일명·문서 콘텐츠는 각자의 상속/명시값을 유지하며 전역 TextBlock 글꼴을 새로 덮지 않았다.

글꼴은 SVG를 FontForge로 내보낸 TTF를 동봉·복사하는 구조다. 아이콘 생성 스크립트를 글꼴의 매 빌드 생성으로 세지 않는다. 현재 native 분기의 공통 글꼴 리소스 설정은 뷰 생성 전 한 번이며, MultiSkin=false에서 live 변경 구독과 Loaded의 글꼴 재설정은 비활성이다. 남은 FitIcons의 Loaded·viewport·margin 처리는 아이콘 기하 경로다. 정독한 소스에서 매 클릭/프레임 글꼴 생성·파일 재읽기는 찾지 못했지만 WinUI의 레이아웃·래스터·fallback 비용이 0이라는 뜻은 아니다.

별도 v0.441.1 Test 앱의 실제 요청 글꼴을 조회했다. `Display`·`Test build` 제목은 KOTU Fit·20·굵기 600, 일반 설명문은 `Malgun Gothic`·14·400이었다. 메뉴 10개는 KOTU Fit·14·400이었다. 시스템 변형에서는 제목과 메뉴가 `FontFamily.XamlAutoFontFamily`를 통해 이 환경의 `Malgun Gothic`으로 바뀌었고 크기·굵기는 그대로였다. 제목/본문의 크기와 강조 계층까지 같게 만든 것은 아니다. 세 회차의 실제 창·DPI·저장 기하는 같았지만 글꼴의 줄높이가 달라져 아래 항목 위치도 달라졌다. 예를 들어 제목 높이는 21.400→26.602였고 같은 viewport의 Editor decor diagnostics 위치가 아래로 내려갔다. 요청 family 값은 실제 문자별 렌더링 face와 구분한다.

성능 대조는 A1(현재 글꼴)→B(공통 UI만 시스템 글꼴)→A2(현재 글꼴 재확인) 순서였다. 각 16작업(메뉴 8·전환 8)·128마커와 같은 계측 코드를 사용했고 실제 시간은 100.929/88.492/94.083초였다. 공통 `KotuControlFontFamily` 할당 한 줄만 바꿨으며 다른 DesignRuntime 글꼴 경로와 자산은 그대로다. 후속 소스 감사에서 Hardware 그래프도 이 공통 리소스를 읽는 것으로 확인했다. 그래프 코드·기하는 유지됐지만 새로 생성한 그래프의 요청 글꼴은 바뀌므로, 이전 조사 원본의 그래프 글꼴 불변 설명은 정정한다. 원문·집계 수치는 그대로 보존한다. KOTU Fit 전면 제거나 v0.432.0 이전 실행본 비교는 아니다.

| 앱 콜백 기준 관측(ms, A1/B/A2 순서) | A1 | B | A2 |
|---|---:|---:|---:|
| 메뉴 Opening→Opened 중앙값(각 8회) | 8.314 | 6.520 | 6.879 |
| Settings ItemClick→첫 Rendering 중앙값(각 3회) | 46.087 | 44.827 | 46.425 |
| Hardware 같은 중앙값(각 3회) | 37.167 | 46.670 | 37.505 |
| 첫 측정 Archive ItemClick→첫 Rendering | 345.386 | 313.410 | 337.608 |
| Archive 재방문 같은 값 | 34.744 | 31.870 | 80.787 |
| 전체 구간 High 큐 최대 | 47.002 | 63.098 | 91.479 |
| 전체 구간 Low 큐 최대 | 468.546 | 329.337 | 417.932 |

High/Normal의 100ms 초과는 세 회차 모두 0, Low는 3/2/3건이고 500ms 초과는 모두 0이었다. 전체 GC 정지는 180.110/153.918/130.547ms이며 pending·drop·enqueue reject·worker 오류는 없었다. 개별값과 같은 모듈의 중앙값은 원문에 연결한 공통 집계에 보존했다. 순서·서로 다른 대기/실행 시간·기존 캐시·공식 앱·캡처·계측·통제하지 못한 백그라운드 활동이 남으므로 일관된 전체 개선이나 통계적 인과를 주장하지 않는다. 이번 측정 조작에서는 UIA 텍스트 조회를 요청하지 않았다. Settings·메뉴를 이미 방문한 뒤 측정해 콜드 시작도 아니며, 물리 입력·GPU 표시·폴더 준비 완료 시간을 대신하지 않는다. 이번 회차의 High 100ms 초과 0은 이전 A439의 남은 대기 관측을 무효화하지 않는다.

검수 종료 후 Test 원본 28키와 정상 단계/출력을 복원했다. 제품 소스 674개·글꼴/라이선스 34개, 정상 Program.Main·진단 코드 부재를 대조했다. 공식 설정은 조사 시작 사본과 비교해 확인 시각만 달랐고 현재 43키·PID4328을 관측했다. 최초 bare-path 검수 실행 요청 뒤 공식 프로세스만 보인 경과는 기록했으나 원인을 단정하지 않았고 공식 UI 입력·임의 종료/설정 복원을 하지 않았다. `process:` 경로로 별도 Test 창을 구분해 진행했으며 마지막 검수 프로세스는 0이다. 원래 46키 백업과 설치 당시 기하 증거는 그대로 보호한다. [원문·화면·복원 근거](../../history/evidence-index.md)에서 회수한다.

### 도입 전 소스 재구성과 후속 측정

2026-11-27 도입 직전 `f74a2896107075c083883e1ff022e671e11b3e42`(v0.432.2)와 v0.436.0 소스를 별도 Test 앱으로 실행했다. 둘 다 현재 복원한 같은 WinUI DLL을 사용했으므로 과거 공식 배포 바이너리 그대로의 비교는 아니다. 라이트·시스템 기본 앱 배율·실제 709×535 창·같은 TXT 480개 자료와 설정을 사용했다. 폴더 열기·600 아래/위 스크롤·상위 복귀·재방문의 동작 수와 순서는 맞췄으나 요청 간격·총시간은 다르며 캐시는 지우지 않았다.

이후 v0.432.2 공개 Full을 별도로 내려받아 공개 SHA-256과 대조했다. 공식 제품 커밋 `d87dc7db79a8674fdd2799874c0587523d269c63`과 재구성 기준 사이의 제품 소스 차이는 없었고 공식 WinUI DLL도 현재 검수본과 같은 해시였다. 이 비교에서 부동 의존성이 WinUI 바이너리 차이를 만들었다는 가설은 뒷받침되지 않는다. 보호 보존본의 캐시 패키지는 공개 Full과 같지 않았으므로 별도 다운로드 검증과 구분한다. 근거는 `artifacts/a439-followup/preskin-official/verification.json`이며, 재구성 Test 앱의 조작을 과거 공식 실행 파일 자체의 조작으로 바꾸어 부르지 않는다.

새 계측을 넣기 전 기존 `NavDiagnostics`로 본 폴더 레이아웃 구간은 현재 229/248ms, 도입 전 136/276ms였다. 반복에서 순서가 뒤집혔으며 스크롤 후 최장 heartbeat 간격도 양쪽 모두 약 2.6초였다. 이 값은 물리 입력부터 화면 표시까지의 시간이나 전체 UI 정지의 직접 증명이 아니다. 같은 의존성으로 재구성한 도입 전 라이트 메뉴도 강조가 약했다. 현재 일반 Button의 흰색 계열 hover와 밝은 팝업 배경의 대비를 별도로 다룬다.

그 뒤 두 단계 복사본에만 같은 제한된 메서드·입력·Rendering 콜백 계측을 넣었다. 도입 전/현재의 최장 Rendering 콜백 간격은 약 2.73/2.62초였으며 각각 2초 이상 간격이 12회였다. 현재 추가 오버레이 크기 처리의 최대 한 호출은 약 58ms이고 긴 간격은 해당 처리 밖에서도 나타났다. 유휴·포인터를 빈 정보 패널에 둔 조건에서도 긴 간격이 남았다. 오버레이 처리가 긴 지연의 원인이라는 가설은 이 자료로 뒷받침되지 않는다. 중첩 메서드 시간은 합산하지 않으며 콜백 간격을 GPU 표시 시간으로 바꾸어 부르지 않는다.

초기 관리 코드 CPU 표본은 대부분 WinUI 네이티브 진입의 `UNMANAGED_CODE_TIME`으로 남아 실제 네이티브 원인을 식별하지 못했다. 이 표기는 CPU 사용률이나 정지 시간 자체가 아니다. Windows CPU 추적은 프로파일 정책 오류 `0xc5585011`로 시작하지 못했고 기록이 실행 중이 아님을 확인했다. 자동 승인 거절이 아니며 Windows 정책은 변경하지 않았다. 새 자료로 회귀 배수·전체 속도 해결·GC 제거를 주장하지 않는다. 도구 캡처·계측·백그라운드·캐시·초기 비교의 빌드 서버/메모리 영향은 남은 교란 요인이다.

로컬 `artifacts/a439-followup/normal-comparison.json`, `results/`의 `preskin-folder-detail-r1`·`current-folder-detail-r1`과 대응 actions, `current-idle-detail-r1`·`current-pointer-away-r1`, `current-*-profile.nettrace`에 근거를 보존했다. 준비 소스 해시·빌드·계측 manifest와 `ui-restoration.json`이 조건을 연결한다. 검수는 정상 종료했고 Test 원본 28키를 바이트 복원했다. 공식 43키는 시작 전과 같으며 공식 앱·Windows 설정을 조작하지 않았다.

### 메뉴 수정안의 정상 빌드와 화면 검증

시작 메뉴 항목에 네이티브 `SubtleButtonStyle`을 공유하고 기존 글꼴·시스템 초점 표시·크기·배치를 유지하는 수정안을 정상 publish했다. 이 스타일은 테마별 hover/pressed/disabled 자원을 사용하며 조회에 실패하면 진단을 남기고 기존 네이티브 버튼으로 돌아간다. 루트 소스 658파일과 native 참조 override 1개, 글꼴·라이선스 34개, 정상 진입점과 당시 진단 타입 부재를 대조했다. 로컬 native DLL은 기존 검증본을 재사용했다. 당시 DLL 식별자와 화면 근거는 `artifacts/a439-followup/menu-ui-verification.json`에 보존했다. 그 파일의 원래 `NormalBuild` 참조인 `product-build-verification.json`은 최신 빌드로 덮어쓰는 경로이므로 지금 내용을 첫 메뉴 빌드의 근거로 쓰지 않는다. 이 첫 검증은 `MainWindow.xaml.cs`만 수정한 상태이며 이후 캐시 수리와 최종 정상 검증은 아래 후속 절을 따른다.

계측 없는 정상 빌드의 라이트와 단계 복사본에서 `Application.RequestedTheme=Dark`를 초기화 전에 적용한 전체 앱 다크 시작에서 메뉴 강조와 키보드 초점을 관측했다. 후속 계측 시작 전 직접 메뉴 버튼 10개가 모두 실제 `SubtleButtonStyle`을 참조함을 확인했고 글꼴 14·아이콘 16·간격 12·최소/실제 높이 36·패딩 10,8·시스템 초점 표시를 기록했다. 메타데이터 수집 때 메뉴가 닫혀 `IsLoaded=false`·`ActualWidth=0`이므로 실제 폭 통과로 해석하지 않는다. 포인터 위치는 우클릭으로 옮겼으며 순수 호버 입력이 아니다. 자동화의 파란 커서 효과를 제품 그림자로 세지 않는다. 다크 시작은 OS 테마 변경이나 실행 중 전환 검증이 아니며 Windows 설정 실행은 도구 응답 오류로 실패했다. 화면·런타임 조건은 `menu-ui-verification.json`과 연결된 Light/Dark PNG·`MenuSetup` 결과를 따른다.

### 응답 대조와 네이티브 스택

단계 전용 `A439ResponsivenessProbe`는 우선순위별 대기 콜백을 하나로 제한해 High/Normal/Low 디스패처 대기와 별도 워커의 호출 지터를 기록한다. v1의 `DispatcherPings=false`도 100ms 워커는 남으므로 무워커 대조가 아니다. v2의 `SampleWorker=false`·`DispatcherPings=false`는 워커를 시작하지 않고 Rendering 콜백만 기록한다. 고정 버퍼·오버플로 기록, 측정 전 메뉴 메타데이터와 종료 후 저장을 사용하며 강제 GC·측정 중 트리 탐색은 없다. 콜백 간격과 큐 대기는 물리 입력부터 GPU 표시까지의 지연이 아니다.

빈 뷰의 다크·라이트 회차에서는 2초 이상 공백이 없었다. 같은 709×535 창·TXT 240개 `folder-a`에서는 다음을 관측했다. 전체 회차 조건과 값은 `artifacts/a439-followup/responsiveness-summary.json` 및 `results/response-*`에 둔다.

| 조건 | 구간 | 최장 Rendering 간격 | 2초 이상 간격 |
|---|---:|---:|---:|
| Preview, v2 무워커 | 49.007초 | 2,570.871ms | 12회 |
| Preview, 워커·세 우선순위 관측 | 66.072초 | 2,617.627ms | 16회 |
| List, v2 무워커 | 47.611초 | 427.687ms | 0회 |

Preview의 세 우선순위 관측 회차는 큐 대기 최대 약 2.58초·p95 약 2.4초였고 해당 구간의 프로세스 GC 정지는 0이었다. 이를 GC 전체 제거로 확대하지 않는다. List 회차에는 진단 helper 준비·빌드가 겹쳤으므로 엄밀한 동일 조건 대조가 아니며, Preview 타일 경로를 우선 조사할 근거로 한정한다. 외부 CPU 표본·관리 추적을 수집할 때 긴 공백이 줄어드는 관측 변화가 있었으나 인과는 미확정이다. 캡처 전후 대조도 캡처 자체를 원인으로 확정하지 못했다. 측정 중 컴퓨터 도구에 UIA 조회를 요청하지 않았다는 조건은 시스템 전체에 UIA 호출이 없었다는 보증이 아니다.

별도 시점의 네이티브 덤프 세 개를 Microsoft 공식 DbgEng와 심볼로 오프라인 분석했다. 모두 UI 스레드에서 WinUI `ItemsControlAutomationPeer::GetModernItemsControlChildrenChildrenHelper`·`ListViewBaseAutomationPeer::GetChildrenCore`, `ContainerFromItem` 또는 `GetItemPeerFromChildrenCache`와 UIAutomationCore `CrossProcess_BulkFetch`·`RemoteUiaNodeStub::Incoming_BulkFetch` 경로를 확인했다. 이는 구체적인 외부 UIA 요청 처리 경로의 관측이며 요청 클라이언트의 신원·발생 조건이나 전체 지연의 원인 입증은 아니다. 성능 회차 밖에서 수행한 덤프 수집 자체도 각각 약 1.21/0.92/0.92초가 걸렸으므로 그 간섭을 대기 시간에 합치지 않는다. 근거는 `results/native-preview-r1-stack.json`부터 `r3`까지와 각 `.dmp.capture.json`, 도구의 `tools/native-stack/abi-evidence.json`·`usage-and-validation.json`이다. WPR 정책을 우회하거나 Windows 설정을 바꾸지 않았다.

### 캐시 범위의 반전 검증과 후속 수리

빌드·프로파일러를 중단한 같은 프로세스에서 Preview→List→Preview를 비교했다. Preview의 긴 큐 대기가 재현됐고 List에서는 2초 이상 Rendering 공백이 없었지만, 마지막 Preview의 대부분 구간도 조용했다. 외부 요청 빈도가 일정하다는 보증은 없다. 조건·원자료는 기존 `responsiveness-summary.json`의 `MatchedModeComparison`과 대응 actions에서 회수한다.

사용 중인 WinUI DLL의 소스 커밋 `c03f50c96989525a1487cf9404f2306b314a23d0`를 대조했다. [항목 자식 열거](https://github.com/microsoft/microsoft-ui-xaml/blob/c03f50c96989525a1487cf9404f2306b314a23d0/dxaml/xcp/dxaml/lib/ItemsControlAutomationPeer_Partial.cpp#L278-L341)는 화면 밖을 포함한 캐시 구간 전체에서 피어·컨테이너를 찾으며, [다음 형제 탐색](https://github.com/microsoft/microsoft-ui-xaml/blob/c03f50c96989525a1487cf9404f2306b314a23d0/dxaml/xcp/dxaml/lib/AutomationPeer_Partial.cpp#L314-L337)은 부모 자식 목록을 다시 요청한다. 세 네이티브 스택과 같은 경로다. [CacheLength 계약](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.itemswrapgrid.cachelength?view=windows-app-sdk-1.8)의 기본값은 4이며 화면 밖 선행 생성량을 정한다.

단계 계측 v3는 측정 전 한 번만 제한된 트리 탐색으로 실제 캐시·표면을 읽고, 별도 F8 준비에서 캐시값을 바꾼다. F10 측정 중에는 탐색·캐시 변경을 하지 않는다. 실행 중 4→1 대입의 읽기 확인은 성공했지만 대기와 스크롤 왕복만으로는 기존 216개 컨테이너가 줄지 않았다. 이 회차들을 유효한 축소 비교로 세지 않는다. 부모 폴더 이동 후 같은 폴더에 재진입하자 캐시가 줄었고 다음 반전 결과를 얻었다.

| 동일 프로세스의 캐시값 순서 | 실제 캐시 항목 | High 큐 최대 대기 | 2초 이상 Rendering 공백 |
|---|---:|---:|---:|
| 1 | 90 | 520.808ms | 0회 |
| 4로 복원 | 216 | 2,501.697ms | 6회 |
| 다시 1 | 90 | 560.097ms | 0회 |

각 회차는 같은 709×535 창·TXT 240개와 부모 타일을 합한 241항목·가시 범위 0~47을 유지했다. 캐시 규모의 지연 기여는 줄이기·복원의 반복으로 확인했으며, 네이티브 UIA 반복 탐색이 그 비용 경로를 설명한다. 측정 구간은 44.701/34.781/42.432초로 다르고 GC 정지도 39.519/84.991/45.194ms였다. 외부 클라이언트 신원·요청 빈도, 전체 입력 지연이나 스킨 도입 회귀 배수까지 확정한 것은 아니다. 별도 접근성 스냅샷 API의 짧은 반환 시간은 새 네이티브 UIA 요청의 수행 시간으로 세지 않는다. 근거는 `CacheExperiments`, `results/response-cache*-reload-*`, `response-cache-actions.json`·`response-cache-snapshot-returns.json`이다.

수정안은 `TileGrid.ItemsPanel`에 기존과 같은 네이티브 `ItemsWrapGrid`·가로 방향을 명시해 생성 시점부터 캐시를 제한한다. 첫 `CacheLength=1` 제품 후보는 런타임 조작 없이 6열에서 90개 캐시·최대 High 큐 대기 516.804ms·2초 이상 공백 0회를 확인했다. 그러나 좁은 창의 12열에서는 180개 캐시·1,334.387ms가 남았다. 같은 12열에서 단계 준비로 0.25를 적용하고 폴더에 재진입하자 가시 96개와 전체 241항목을 유지한 채 캐시 108개·최대 대기 347.978ms로 줄었다. 큰 폭 휠 이동 후 타일 표시, 클릭 선택→End→Enter로 마지막 `item-240.txt` 열기와 내용 표시를 확인했다. API의 오래된 초점 설명은 실제 키보드 동작 근거로 세지 않았다.

이 첫 후보의 근거는 `results/response-product-cache*`, `response-product-cache-actions.json`과 `product-cache025-*.png`다. 단계 적용 결과와 뒤의 소스 자체 빌드·최초 생성 검증은 구분한다.

### 크기 변경 때의 과다 실현과 측정 전 치수 적용

캐시 0.25 소스 자체의 정상 publish와 v3 계측 빌드를 마친 뒤, 런타임 캐시 덮어쓰기나 F8 없이 작은 창 6→9→12열에서 2560×1032로 최대화했다. 캐시 속성은 0.25였지만 측정 전 스냅샷에서 가시 60개에 전체 241개 컨테이너가 남았다. 43.873초 회차에서 High 큐 최대 대기 3,034.558ms·2초 이상 Rendering 공백 13회를 관측해 캐시값만 바꾸는 후보의 한계를 확인했다. 회차 중 큰 휠 이동은 있었으나 전체 컨테이너 관측은 그 이전이다. 작은 창 최초 6열과 12열 결과를 포함한 실패 근거는 `results/response-final025-*-r1.json`과 `responsiveness-summary.json`의 `Final025Checks`에 보존한다.

정확한 WinUI 소스의 [컨테이너 생성 루프](https://github.com/microsoft/microsoft-ui-xaml/blob/c03f50c96989525a1487cf9404f2306b314a23d0/dxaml/xcp/dxaml/lib/ModernCollectionBasePanel_Partial.cpp#L1280-L1328)는 기존 컨테이너가 있으면 계속 진행하며 새 컨테이너에만 생성 범위 조건을 적용한다. [ItemWidth/Height 변경](https://github.com/microsoft/microsoft-ui-xaml/blob/c03f50c96989525a1487cf9404f2306b314a23d0/dxaml/xcp/dxaml/lib/ItemsWrapGrid_Partial.cpp#L110-L138)은 측정 무효화와 [캐시 버퍼 재설정](https://github.com/microsoft/microsoft-ui-xaml/blob/c03f50c96989525a1487cf9404f2306b314a23d0/dxaml/xcp/dxaml/lib/ModernCollectionBasePanel_WindowManagement_Partial.cpp#L771-L790)을 수행하지만 그 자리에서 기존 컨테이너를 제거하지 않는다. 이는 앞선 런타임 축소 시 컨테이너 유지 관측과 맞는다. 확대된 뷰포트를 이전 작은 타일 치수로 먼저 측정해 과다 실현한 뒤 치수를 보정한다는 원인 추론에 따라 적용 시점을 수정했다.

새 후보는 `ThumbnailExplorer.MeasureOverride`에서 들어온 가용 폭으로 기존 네이티브 패널의 치수를 먼저 적용한다. 첫 패널은 [네이티브 측정 전에 발생하는 Loading](https://github.com/microsoft/microsoft-ui-xaml/blob/c03f50c96989525a1487cf9404f2306b314a23d0/dxaml/xcp/core/core/elements/framework.cpp#L1474-L1498)에서 같은 폭을 사용한다. 열 변경도 측정을 무효화하고 실제 치수가 바뀔 때만 기존 논리 앵커 보호를 적용한다. 이전 뷰포트 폭으로 새 폭을 다시 제한하지 않으며 기존 배치 후 보정식은 유지한다. ItemsSource·패널·선택·접근성 피어를 교체하지 않고 고정 6/9/12열·타일 비례 계산을 보존한다.

`response-measure025-normal-build.json`은 정상 진입점·658개 제품 소스·34개 글꼴/라이선스 일치와 probe 부재를 확인했다. 로컬 native DLL 재사용은 공식 전체 native 빌드를 대체하지 않는다. 이어 새 계측 빌드 `response-measure025-r1`을 소스 캐시 0.25·F8/런타임 덮어쓰기 없이 검수했다.

| 치수 적용 수정 후 회차 | 실제 캐시 / 가시 항목 | High 큐 최대 대기 | 2초 이상 Rendering 공백 |
|---|---:|---:|---:|
| 작은 창 최초 6열 | 54 / 48 | 391.664ms | 0회 |
| 같은 6→9→12열→최대화 순서 | 108 / 60 | 408.951ms | 0회 |
| 새 프로세스 큰 창 최초 6열·혼합 파일 | 36 / 30 | 567.390ms | 0회 |

각 회차는 48.308/57.132/227.687초이며 마지막에는 컨텍스트 압축 대기가 포함됐다. 앞의 실패 회차와 수정 후 최대화 회차 모두 2600 휠 왕복을 사용했지만 기간·입력 시점이 같지 않은 단회 결과다. GC 정지도 각각 23.512/241.773/594.695ms로 남아 있다. 이 관측은 치수 적용 시점 수정 후 해당 과다 실현 재현이 줄었음을 뒷받침하며 모든 지연 해결·스킨 회귀 배수·GC 제거·물리 입력 지연을 증명하지 않는다. 원자료와 전체 수치는 `results/response-measure025-*-r1.json` 및 `responsiveness-summary.json`의 `ResizeSizingCandidate`에서 회수한다.

계측본에서 작은/큰 창 6·9·12열 배치, 큰 휠 이동, 열·창 크기 변경 후 `item-101` 선택 정보 유지, 타일을 다시 클릭한 뒤 End→Enter로 `item-240.txt` 본문 표시를 확인했다. 제목줄 조작 뒤 Enter는 전체 화면 전환으로 이어졌으므로 전체 키보드 초점 유지나 정확한 픽셀 앵커 통과로 세지 않는다. 새 프로세스의 큰 창 혼합 241항목은 PNG/TXT 내용과 PDF 확장자 대체 표시까지 관측했고 PDF 썸네일은 미확인이다. 근거는 `results/response-measure025-actions.json`과 `measure025-*.png`다.

새 치수 적용 코드·원자료 수치·문서의 독립 검토에서 구체적 결함을 찾지 못했다. 위 계측 결과와 다음 정상 제품 후보의 기능 검증은 구분한다.

### 정상 제품 검증과 공식 배포·설치

root 원본을 `normal-source`에 다시 복사해 메뉴·캐시·치수 적용 수리를 함께 정상 publish했다. `artifacts/a439-followup/final-normal-build.json`은 제품 소스 658개·글꼴/라이선스 34개 일치, 정상 `Program.Main`, Test=true·Standalone=false, 네 종류 A439 probe·진단 하네스 부재를 확인한다. 강제 테마도 없으며 `final-validation.json`의 전체 시험은 1,553개 통과·실패/건너뜀 0이다. 별도 Standalone 빌드는 경고/오류 0과 Test=false·Standalone=true를 확인했다. 이 로컬 검증의 제품 버전은 v0.436.0이며 native DLL은 기존 검증본을 재사용했다.

이 무계측 정상 앱의 709×535 라이트 화면에서 메뉴 항목 강조와 Tab 키의 네이티브 초점 표시를 확인했다. Archive 우클릭으로 포인터를 옮겼으므로 순수 호버 입력은 아니며 파란 커서 효과는 제품 표시에서 제외한다. TXT 240개와 부모 타일의 작은 6→9→12열 후 2560×1032 최대화, 2600 휠 아래/위 왕복을 확인했다. 이어 `item-029`를 클릭하고 큰 9→6열로 바꿨을 때 선택 정보가 유지됐으며 추가 타일 클릭 없이 End로 `item-240` 선택 후 Enter로 TXT 본문을 열었다. 이는 해당 열 변경 키보드 경로의 기능 확인이며 제목줄 조작 후 초점·전체 초점 유지·정확한 픽셀 앵커나 새 지연 측정으로 확대하지 않는다. 앞선 혼합 파일의 PDF 확장자 대체 표시도 PDF 썸네일 통과로 바꾸지 않는다.

근거는 `final-normal-ui.json`·`final-normal-*.png` 13개다. 앞선 메뉴 단독/강제 다크 단계와 현재 정상 UI의 DLL·화면 근거는 서로 구분한다. 검수 앱을 Alt+F4로 정상 종료한 뒤 프로세스 없음과 Test 원본 28키 바이트 복원, 공식 43키·OS 불변을 `ui-restoration.json`에 기록했다.

이후 v0.437.0과 변경 설명을 반영한 정상 publish에서도 제품 소스·34개 글꼴/라이선스·정상 진입점·배포 식별자와 진단 타입 부재를 대조했다. 근거는 `versioned-normal-build.json`이며 필수 검사와 최종 독립 검토도 통과했다. 제품 커밋·즉시 push 후 공식 build/release가 모두 성공했고 전체 native 빌드·1,553시험·시작/설치·Standalone 검증을 마쳤다. `workflows.json`·`official-release/verification.json`은 공개 태그·latest·8자산 메타데이터·본문, Full/Delta/Setup·세 피드 해시와 공식 패키지의 글꼴/라이선스·정상 진입점·배포 식별자·probe 부재를 연결한다. Portable·Standalone 자산은 이 로컬 대조에서 메타데이터만 확인했으며 다운로드 해시 검증으로 확대하지 않는다.

2026-11-27 정식 Settings → Updates의 다운로드·Install and restart로 v0.436.0에서 v0.437.0으로 교체했다. `pre-install-v0.437.0-ready.json`에서 보호 v0.436.0 백업 1,191파일을 재검증했고 백업·상위 원본 기준 JSON은 덮어쓰지 않았다. `installed-release-verification.json`은 공개 해시를 확인한 공식 Full과 설치 1,188파일 각각의 SHA-256, 두 설치 도우미의 이름/위치 매핑, 추가 제품 파일 없음과 재시작 직전 43설정키·값·파일 해시 일치를 기록한다. 추가 파일 검사는 `KOTU.exe.WebView2` 런타임 캐시를 제외했다. 보호 백업 이후 설정 차이는 업데이트 확인 시각뿐이며 설정을 덮어쓰지 않았다. 새 공식 프로세스의 H/W Info 화면·정상 창 크기와 기존 시작 오류 로그 불변은 `official-update-ui.json`에서 회수한다.

앱이 설치 준비한 Full ZIP의 전체 SHA-256은 공개 Full과 달랐다. 두 ZIP의 1,193항목(앱 파일 1,188개)은 이름·길이·압축 해제 바이트의 SHA-256이 모두 같았으며, 압축된 길이는 221항목에서 다르고 항목 순서도 달랐다. 타임스탬프 차이는 없었다. 이는 ZIP 표현의 차이이며 델타 재구성 경로를 직접 추적해 원인을 확정한 것은 아니다. `app-update-package-comparison.json`과 별도 독립 재계산에 이 대조를 보존했고, 설치 파일은 공개 해시를 검증한 공식 Full을 기준으로 확인했다. 두 ZIP 전체 파일이 동일하다고 표현하지 않는다. 현재 제품·설치 판정은 [HANDOVER](../../HANDOVER.md), 미관측 환경과 재현 시의 기존 충돌 조사는 각 정본을 따른다.

### 도입 전후 코드 조사

도입 전 `f74a289`와 도입 `db101e7` 이후를 대조했다. 네이티브 컨트롤 상태 표현을 전역 사용자 정의 템플릿과 [LiveDesign](../../../src/KOTU.App/Appearance/LiveDesign.cs)의 요소별 상태 관리로 바꾼 것이 주요 구조 변화다. 단순 래퍼 한 겹의 추가로 설명하지 않는다.

- 호버·초점·선택·눌림과 일부 네이티브 상태 변경이 즉시 `Refresh`/`Apply`로 모인다. 동일한 최종 상태를 생략하는 캐시가 없어 한 조작의 여러 경로가 겹칠 수 있다.
- [DesignSurface](../../../src/KOTU.App/Appearance/DesignSurface.cs)는 그릴 때 자식을 비우고 도형·브러시를 다시 만들며, [DesignOverlay](../../../src/KOTU.App/Appearance/DesignOverlay.cs)는 즉시 그린 뒤 Arrange를 무효화한다. Original도 이 경로를 사용한다.
- 최초 `Track`의 `Load` 내부 갱신과 외부 `Refresh`가 중복된다. 팝업·가상화 컨테이너의 여러 연결 요청, 원본과 오버레이 양쪽의 크기 변경 처리도 겹칠 수 있다.

위 경로는 코드로 확인한 추가 작업이다. 매 프레임 전체 트리를 무한 순회하거나 동일 핸들러가 무제한 누적되는 결함, 일반 호버 경로의 동기 파일 I/O는 이번 정독에서 확인하지 못했다. 과거 A427 하네스의 GC 지연 자료는 비교군 작업량·관측 횟수·측정기 할당 영향이 달라 현재 지연의 배수나 원인 증명으로 쓰지 않는다. 현재 Original과 단일 활성 스타일의 동일 조작 비교로 기여도를 판단한다.

### 실측과 비교 판정

2026-11-26 v0.435.0과 복원 후보의 소스 복사본을 별도 Test 검수본으로 비교했다. Original·라이트·앱 배율 200, Preview의 로컬 TXT 240개, 실제 캡처 709×535와 최대화 1920×1032를 사용했다. 저장 창 크기 1200×850만으로 실제 화면 크기를 가정하지 않았다. 제품 소스는 계측 때문에 수정하지 않았다. 아래 전후 회차는 같은 동작 수·순서·스크롤 입력·화면 크기이며 요청 간격과 총시간은 다르다.

| 완료 회차 | 실제 조작 | 구간 시간 전→후 | UI 관리 할당 전→후 | Refresh 전→후 | 프로세스 GC 정지 전→후 |
|---|---|---:|---:|---:|---:|
| 메뉴 | 열기·Archive/Video/Document 우클릭 포인터 이동·Escape 1회 | 36.72→41.91초 | 2,498,320→182,936바이트 | 628→0회 | 76.985→0ms |
| 폴더 재방문 | 열기·600 아래/위 스크롤·상위 폴더 복귀 | 47.31→48.02초 | 122,734,712→11,862,840바이트 | 13,415→0회 | 5,118.870→614.580ms |
| 창 | 최대화·원래 크기 복귀 | 26.19→29.86초 | 3,740,616→162,136바이트 | 212→0회 | 623.675→0ms |

근거는 로컬 `artifacts/a439-review/results/`의 `baseline-menu-r2`, `baseline-folder-r2`, `baseline-resize-r1`과 `candidate-menu-r1`, `candidate-folder-r1`, `candidate-resize-r1` 결과 JSON·대응 `-actions.json`이다. 입력 뒤 화면만 캡처했으며 측정 도중 UIA 전체 트리·강제 GC·결과 파일 쓰기는 하지 않았다. 우클릭을 포함하므로 순수 호버 실험으로 부르지 않는다. UI 할당은 계측 영향을, GC는 다른 스레드의 작업도 포함한다. 디스패처 대기 시간은 입력부터 렌더까지의 지연이 아니며 inclusive AttachTree/Load/Refresh 시간과 중첩 Draw 호출은 합산하지 않는다.

기존 첫 폴더 회차 `baseline-folder-r1` 후 캐시를 지우지 않고 새 프로세스에서 반복해도 큰 비용이 유지됐다. 후보도 캐시를 지우지 않았다. 요청 간격 차이, 후보 트리에 일시적으로 남은 시험 결과 폴더 한 항목, 스냅샷과 프로세스 전체 GC 영향 때문에 엄밀한 마이크로벤치로 보지 않는다. 후보 세 회차의 AttachTree/Load/Refresh·도형 그리기 호출은 모두 0이며 추가 스킨 처리와 관리 할당·GC 정지 감소가 확인됐다. 반면 폴더의 최장 디스패처 대기는 2,638.83→2,711.12ms로 줄지 않았고 메뉴 p95도 289.44→295.51ms로 비슷했다. 전체 입력 지연 해결이나 개선 배수로 확대하지 않는다.

첫 `baseline-menu-r1`은 WinUI 네이티브 오류로 종료돼 결과가 없으며 비교에서 제외한다. 같은 DLL의 유휴 명시 정지·10초 자동 종료, 메뉴를 열어 둔 15초 자동 종료와 변경 전 네 회차·후보 세 회차는 저장 후 프로세스 생존을 확인했다. 따라서 자동 종료가 원인이라는 추측은 채택하지 않으며 최초 충돌 원인은 미확정이다. WER와 실패 조작 기록을 보존한다. 종료 뒤 검수 설정은 원본 바이트로 복원했고 공식 앱은 조작하지 않았다.

### 메뉴 호버 누락의 코드 근거

시작 메뉴의 모듈 항목은 일반 Button이다. 변경 전 v0.435.0의 전역 `KotuButtonTemplate`은 `PointerOver` 상태를 비우고 [CommandColors](../../../src/KOTU.App/Appearance/LiveDesign.Appearance.cs)에 표시를 맡겼다. 이 자원은 후보의 [비활성 자원](../../../src/KOTU.App/Appearance/MultiDesignResources.xaml)에 보존했다. [OriginalDesignPalette](../../../src/KOTU.App/Appearance/OriginalDesignPalette.cs)가 평상시와 호버에 사용하는 `ControlFillColorDefault`와 `SubtleFillColorSecondary`는 현재 WinUI 다크 리소스에서 모두 `#0FFFFFFF`이며 같은 배경에 합성된다. 폴백도 같은 색이다. Original 도형에 별도 호버 변화가 없어 다크에서 시각 변화가 사라지는 경로다. 라이트의 두 토큰은 달라 같은 증상으로 확대하지 않는다. 실제 원래 디자인과 복원 결과는 화면으로 대조한다.

### 복원 후보 구현

기존 스킨 구현·카탈로그·자료와 저장된 `display.design`은 보존하되 선택 UI와 동적 스킨 런타임은 활성 제품 경로에서 사용하지 않는다. `AttachWindow`만 끄지 않고 Managed/직접 등록·구독도 상태 생성 전에 차단한다. 빈 상태 템플릿과 투명 자원을 그대로 두면 체크·선택·호버가 사라지므로, 단일 활성 스타일에 네이티브 상태와 원래 테마를 함께 복원한다. 버튼·바·트리 공통 치수, A426 배치와 A433 고정 열/비례 조작부, 원래 독립 설정인 `display.thinControls`는 유지한다. 메뉴의 normal/hover/pressed/disabled/키보드 focus를 다크·라이트·고대비에서 확인하고 열린 모듈·문서·선택 상태는 재생성하지 않는다.

후보는 `DesignRuntime.MultiSkinEnabled` 정책으로 활성 프로필과 저장 선택을 분리한다. `LiveDesign`의 모든 등록 진입점과 `DesignScope.RequestManagement`를 차단하고, 공통 아이콘은 고정 글리프를 사용한다. 다만 `DesignScope.SetRole`·`SetOriginalFontSize`의 약한 참조 상태 저장은 남아 있으므로 모든 상태 생성이 없어졌다고 확대하지 않는다. 기존 App 자원 57개와 커스텀 템플릿은 [비활성 자원](../../../src/KOTU.App/Appearance/MultiDesignResources.xaml)에 보존했다. 활성 [App.xaml](../../../src/KOTU.App/App.xaml)은 네이티브 상태와 기존 조작부 치수를 사용하며, 열린 파일의 굵기는 엔진 없이 직접 반영한다. 구현 자료 보존은 스위치 한 줄로 전체 기능을 재활성화할 수 있다는 약속이 아니다.

후보의 Core 시험 778개와 독립 코드 검토를 통과했다. 라이트에서 6열 타일의 비례 체크 표시·선택 분리, TXT 열기, 비활성 Fit 메뉴와 저장된 `ink`의 보존·스킨 선택 UI 숨김을 확인했다. 루트 `RequestedTheme`만 다크로 바꾼 최초 진단에서는 하드웨어 패널이 라이트로 남았으나, 다음 단계 복사본에서 `Application.RequestedTheme`을 초기화 전에 다크로 설정하자 해당 배경도 다크로 표시됐다. 이 전체 앱 다크 시작에서 메뉴 호버·키보드 초점, 체크·현재 선택 분리와 TXT·비활성 Fit 항목을 관측했다. 루트만 바꾼 혼합 화면은 진단 범위의 차이이며 실제 OS 테마 변경·실행 중 전환 성공을 증명하지 않는다. Windows 설정 실행은 같은 도구 응답 오류로 실패했고 OS는 변경하지 않았다.

v0.436.0의 계측 없는 전체 publish·1,553시험과 진단 타입 부재·34글꼴/라이선스 대조를 통과했다. 이 정상 검수본의 라이트 시작·Display에서 스킨 선택 UI 숨김과 저장된 `ink` 보존도 확인했다. 로컬 native DLL은 기존 검증본을 재사용했고, 이후 공식 CI의 전체 native 빌드·시험·설치·Standalone 검증과 v0.436.0 공식 배포·이 PC 설치를 완료했다.

화면과 빌드 조건은 로컬 `artifacts/a439-review/`의 `candidate-light-*`·`candidate-root-dark-menu-*`·`candidate-app-dark-*`·`candidate-display-settings.png`·`product-light-*`와 준비 manifest, `product-build-verification.json`·`test-results/`·`ui-restoration.json`에서 회수한다. 두 계측 파일과 강제 다크 설정은 단계 복사본에만 적용했으며 제품에는 포함하지 않는다. 현재 검수 경계는 [실기기 확인](../../DEVICE-CHECKS.md#a439), 배포·설치는 [현재 상태](../../HANDOVER.md)를 따른다.

## A427–A434 구현과 당시 승인

당시 승인한 방향은 정밀 선형, 둥근 휴머니스트, 솔리드 픽토그램, 편집물 타이포그래피, 터미널 계기판, 촉각적 기계, 굵은 프레임, 접힌 종이, 입체 타일, 픽셀 격자, 손그림 잉크다. 각각 선끝·면·글자의 역할·체크 표시·컨테이너 형태까지 구별했다. 색·굵기만 바꾼 11개 항목으로 완료 처리하지 않는 것이 당시 계약이었다.

| 저장 ID | 영어 표시 이름 | 구별할 조형 |
|---|---|---|
| `original` | Original | 스킨 도입 전의 중립 면·기하 아이콘·조작부 글꼴 |
| `precision` | Precision line | 가는 선과 절제된 평면 경계 |
| `humanist` | Rounded humanist | 둥근 선끝·패널·버튼 |
| `solid` | Solid pictograms | 채운 아이콘과 반전된 작업 막대 |
| `editorial` | Editorial typography | 명조 제목·파일명, 가는 가로 구분선 |
| `terminal` | Terminal console | 고정폭 글자, 문자 기호, 대괄호 체크 |
| `mechanical` | Mechanical controls | 눌린 면과 양각 조작부 |
| `frame` | Bold frames | 굵은 사각 경계와 어긋난 단단한 그림자 |
| `paper` | Folded paper | 접힌 모서리와 종이 층 |
| `isometric` | Dimensional tiles | 앞·위·옆면을 구별한 타일 |
| `pixel` | Pixel grid | 계단형 선과 픽셀 글자 |
| `ink` | Hand-drawn ink | 손글씨와 통제된 불규칙 윤곽 |

## 오프라인 글꼴

시스템 글꼴은 이름으로 참조하고 복사하지 않는다. Nunito Sans와 Barlow Semi Condensed의 한글은 Malgun Gothic으로 보완한다. 편집물의 한글 제목에는 선택 설치인 Batang 대신 Nanum Myeongjo를 동봉한다. 터미널·픽셀·손그림은 한영을 같은 가족으로 표시한다.

동봉 대상은 Nunito Sans Regular/SemiBold, Barlow Semi Condensed Regular/SemiBold, Nanum Myeongjo Regular/Bold, Nanum Gothic Coding Regular/Bold, Galmuri11 Regular/Bold, Gaegu Regular/Bold다. 원본을 수정하지 않고 각 가족의 SIL OFL 1.1 저작권·라이선스 전문과 함께 배포한다. 다운로드 후 TTF 내부 family 이름·문자 지원·크기·해시를 기계적으로 확인한다.

원본 검증에서 두 Nanum 가족과 Galmuri11은 각 두께 모두 한글 음절 11,172자와 인쇄 가능한 ASCII 95자를 포함했다. Gaegu는 한글 2,350자만 포함하고 백틱이 없어 드문 한글·누락 기호에 시스템 보완 글꼴이 필요하다. WinUI 파일 참조의 가족 이름은 `NanumMyeongjo`, `NanumGothicCoding`처럼 공백이 없다. 검증 원본·라이선스·출처와 해시는 로컬 `artifacts/a427-review/fonts/manifest.json`에 있다. 실제 네이티브 렌더링 확인은 별도 단계다.

- [Nunito Sans 원본](https://github.com/googlefonts/NunitoSans/tree/058bd7a2f33d6ad5ef1df985b3db403622016a8c/fonts/ttf)과 같은 커밋의 `OFL.txt`.
- [Google Fonts 고정 원본](https://github.com/google/fonts/tree/06bfe0d62a98375cb09c942fa18e68bd32cff057/ofl)의 `barlowsemicondensed`, `nanummyeongjo`, `nanumgothiccoding`, `gaegu` 폴더와 각 `OFL.txt`.
- [Galmuri 고정 원본](https://github.com/quiple/galmuri/tree/bdb86ae89466a361eb8df861222736b81ff975ef/dist)의 `Galmuri11.ttf`, `Galmuri11-Bold.ttf`, `LICENSE.txt`.

## 설정에서 선택

- 2026-11-23 [A428](../../REQUIREMENTS.md#a428) 요청으로 선택 화면은 **갤러리 하나**로 제공한다. Single view, 보기 전환 라디오, 이전/다음, 별도 큰 미리보기, Show applied design, Open single view와 별도 적용 버튼은 제거한다.
- 갤러리는 전체 화면 썸네일 12개를 적응형 열로 나란히 보여 준다. Original이 첫 항목이다. 높이가 부족하면 설정 화면을 스크롤한다. 카드를 선택하면 그 디자인을 즉시 적용하며 선택 대기·미리보기 상태를 따로 두지 않는다.
- 현재 적용된 카드에만 **Applied** 표식과 강조 테두리를 표시한다. 다른 설정 창에서 바꿔도 같은 표식으로 갱신한다.
- 카드의 작은 예시는 같은 파일·한영 이름·체크·현재 선택·비활성 상태를 사용한다. 실제 사용자 파일이나 모듈을 열지 않으며 실제 UI와 같은 디자인 정의를 사용한다.
- A434부터 기본값은 Original이다. 안정적인 문자열 ID를 `display.design`에 저장하고 키가 없거나 알 수 없는 ID는 기본값으로 처리한다. 기존 11종의 명시적 ID는 유지한다. 기존 `display.thinControls` 키를 삭제하거나 덮어쓰지 않으며 Original에서만 이전의 얇은 조작부 선택을 해석한다.

제거 기능의 복원 기준은 [v0.433.0 제품 커밋](https://github.com/zpstudios/kotu/commit/db101e765d12a35a77f954d2674b18bb912221cc)이다. 당시 `DesignPicker.cs`, `DesignSelection.cs`와 관련 테스트·가이드가 Git에 보존된다. 복원 시 그 구현과 A428 변경을 비교해 필요한 부분을 되살리고 검증한다. A428 당시에는 Single view·이전/다음 등 갤러리 외 제거 기능의 숨은 옵션·사용하지 않는 구현이나 별도 소스 사본을 남기지 않는 정책이었다. 이 정책을 A439에서 비활성화할 스킨 구현·자료에 적용하지 않는다. 해당 자료에는 2026-11-26 사용자의 구현 보존 지시가 우선한다.

## 적용과 보존

- 열린 창과 나중에 생성되는 창·메뉴·가상화된 목록 요소에 같은 선택을 적용한다. Standalone도 현재 세션 안에서 선택할 수 있다.
- 적용 때문에 창이나 모듈을 다시 만들거나 파일을 다시 열지 않는다. 미저장 문서·재생·체크/선택·스크롤·패널 상태를 보존한다.
- 글꼴·아이콘과 버튼·체크박스·기호·입력·정보 표·패널 경계·하단 면을 함께 다룬다. 문서 원문·코드·자막 등 콘텐츠 자체의 글꼴은 기존 역할을 유지한다.
- 명암 테마는 디자인과 별개이며 시스템 Light/Dark를 따른다. 고대비에서는 시스템 상태색과 포커스 식별성을 우선한다. 외부 글꼴은 라이선스와 함께 동봉하고 실행 중 CDN을 사용하지 않는다.
- 하단 높이 44, 기본 버튼 32×32, 텍스트 조작부 84×32와 A426의 공통 버튼 위치를 유지한다. A112 Back/Esc와 F11/F12의 패널 동작도 유지한다.
- 체크한 작업 대상·현재 선택·열린 콘텐츠 표시는 서로 다른 의미로 남긴다. hover/pressed/disabled/focus/mixed 상태를 확인한다.

### 실제 요소 연결 원칙

- 아이콘의 의미와 디자인 정의를 명시 입력으로 받는 같은 팩토리를 실제 UI와 미리보기에서 사용한다. 모듈마다 연결된 Shared 코드의 정적 상태를 공유 상태로 가정하지 않고 Core의 디자인 선택을 단일 출처로 삼는다. 미리보기와 팩토리 내부 도형은 전체 UI 갱신의 하위 탐색에서 제외한다.
- 현재 창의 실현된 요소와 새 창·가상화 컨테이너·팝업은 Loaded 때 연결하고 Unloaded·Closed에서 구독을 정리한다. 갱신은 UI 디스패처에서 수행하며 매 프레임 전체 시각 트리를 훑거나 데이터 항목을 전부 열거하지 않는다. 창을 닫을 때 분리된 요소도 정리할 수 있게 소유 루트를 기억한다.
- 실제로 로드된 요소에 뒤늦은 Unloaded가 오더라도 정상 정리를 먼저 수행한다. 같은 활성 창에 남은 요소에 한해 한 번 재연결을 예약하고, 실행 직전 세대·로드 상태·등록 루트·콘텐츠 제외 여부를 다시 확인한다. 창 종료나 루트 해제에서는 재연결하지 않는다.
- 이름 있는 FontIcon과 바인딩 대상은 같은 객체를 유지한다. 터미널 문자로 바꿀 때 원래 의미 글리프를 별도로 보관하고 외부 글리프 갱신·컨테이너 재활용을 반영한다. FontIcon 내부 글자의 서식은 소유 아이콘에 맡겨 문자 디자인에서 돌아올 때 이전 글꼴이 남지 않게 한다. 버튼 템플릿이 필요하면 초기 구성에만 설정하며 디자인 전환 때문에 모듈·콘텐츠를 옮겨 붙이지 않는다.
- 숨겨 만든 경로 표시줄의 아이콘, 일반 목록의 폴더·파일 아이콘, 새 Hardware 그래프·사양과 파일 메타 정보 글자는 생성 시점에 기존 디자인 수명 관리에 등록한다. Record 소스 템플릿은 같은 관리 setter를 가진 명시적 스타일을 사용한다. 실제 적용은 원래의 Loaded·등록 창·콘텐츠 제외 검증을 따르며, 진단 이벤트 구독에 기대어 제품 연결을 보완하지 않는다. 생성 등록을 위해 센서 갱신 주기나 사양 재생성 구조를 바꾸지 않는다.
- 체크·드롭다운·트리·슬라이더의 네이티브 입력·상태·포커스는 유지한다. 원래 템플릿 상태 대상을 제거하지 않고 필요한 표시 부분만 디자인 기호와 연결한다. 시스템 고대비에서는 재정의한 네이티브 상태 자원에도 시스템 색을 제공한다. 갤러리의 적용 카드 표식과 강조 외곽은 전체 디자인 갱신에서도 보존한다.
- 콘텐츠 제외 정보는 기존 의미 Tag를 덮어쓰지 않는 약한 역할 정보로 전달한다. 문서 편집·Markdown·가상 편집기·WebView·PDF·Office 페이지/본문·인쇄와 문서 텍스트 썸네일을 보호한다. 파일명·메타 정보·문서 도구막대는 UI로 남긴다. 녹음 상태의 빨간 표시와 그래프 의미색은 중립 팔레트로 덮지 않는다.
- 장식은 원래 요소의 외곽을 따르며 목록·패널의 원하는 크기를 늘리지 않는다. 여백이 있는 카드도 바깥 Border를 기준으로 그리고, 콘텐츠·입력 영역을 옮기지 않는다. 스크롤 손잡이·얇은 진행 채움·대기 회전은 네이티브 입력과 애니메이션을 유지하며 디자인 색·모서리·주변 조형을 적용한다.
- [A429](../../REQUIREMENTS.md#a429): 메뉴의 항목 사이·구분선·내부 여백은 연속된 배경으로 뒤 콘텐츠를 가린다. 컨트롤 배경 장식은 그 컨트롤의 직접 템플릿 루트에만 붙이며, 콘텐츠 안의 다른 버튼이나 부모 컨테이너를 대신 사용하지 않는다. 지원하는 장식 루트가 없는 기본·개별 스타일은 원래 배경을 유지한다.
- 크기·굵기는 직접 지정·스타일·네이티브 기본값과 부모 상속을 각각 구분해 한 번만 보정한다. 열린 파일 이름의 강조는 디자인의 기본 굵기 위에서도 구별하며, 새 창·늦게 만든 메뉴·재활용 항목에 누적 보정하지 않는다. 앨범아트의 검정 띠 위 흰 글자처럼 배경과 짝을 이룬 지역 대비색은 보존한다.

## 완료 기준

12개 선택·저장·재실행·기존 창/다중 창 갱신과 갤러리의 적용 표식을 검증한다. 전체 앱의 대표 모듈·메뉴·가상화 타일에서 디자인 누락과 한글 대체 글꼴, 밝고 어두운 테마·배율을 확인한다. 별도 검수 앱의 실제 화면 비교·조작은 [사전 확인 규칙](../../development/official-release-and-install.md)에 따라 추가 승인 없이 진행한다. 현재 구현·검수·배포 상태는 [HANDOVER](../../HANDOVER.md)에 갱신한다.

<a id="a434"></a>
## A434 원래 기본 디자인 복원

2026-11-25 사용자는 스킨 추가 전에 쓰던 외형을 현재 공통 간격·획 규격에 맞춰 복원하고 첫 번째 기본 디자인으로 두도록 요청했다. 원형 기준은 `f74a289`와 당시 실제 화면 `artifacts/a431-review/preskin-selected.jpg`다. Precision은 별도의 디자인으로 유지한다. 과거 코드를 그대로 되돌리거나 원형의 미리보기 배치를 현재 탐색기에 이식하지 않는다.

Original은 중립적인 연속 면과 평평한 패널, KOTU Fit 조작부와 원형 기하 아이콘을 사용한다. 파일명·트리·입력 등은 원래 역할에 맞는 Segoe UI를 사용하고 현재 크기·강조 보정을 유지한다. 원형 아이콘의 중심선을 현재 공통 생성 경로에 연결해 벡터·FontIcon·미리보기의 윤곽을 맞춘다. `display.thinControls=true`이면 같은 `original` ID 안에서 Segoe UI Semilight 조작부와 얇은 아이콘을 사용한다. 별도 13번째 선택지를 만들지 않는다.

디자인 설정이 없는 스킨 도입 전 설정은 저장 내용을 변경하지 않고 Original로 해석한다. 명시적으로 선택할 때만 `display.design`을 저장하며 기존 11종의 문자열 ID와 선택, 무관한 설정을 보존한다. 새 기본값·알 수 없는 ID·기존 일반/얇은 설정의 직접 업그레이드와 선택 저장 후 재시작을 구분해 검증한다. 32-DIP 버튼·44-DIP 하단·22-DIP 트리, 현재 배치와 A433의 고정 6/9/12열·체크/상태 표시 비례 축소를 유지한다. 열린 콘텐츠와 선택·체크·입력 상태를 재생성하지 않는다. 실제 관측과 남은 조건은 [실기기 기록](../../DEVICE-CHECKS.md#native-media)과 [현재 상태](../../HANDOVER.md)에 기록한다.

## A431 미리보기와 실제 화면 차이 진단

2026-11-23 사용자는 Folded paper 실제 탐색기와 Applied 카드 화면을 첨부하고 진단·원인 파악까지만 요청했다. 제품 코드는 변경하지 않았다. 두 원본과 해시·좌표별 색상은 `artifacts/a431-review/actual-paper.png`, `preview-paper.png`, `reference-measurements.json`에 보존했다. 읽기 전용 확인 당시 공식 v0.433.3 제품 커밋 `cb30bb8`, 저장 디자인 `paper`, UI 배율 200%였으며 이는 첨부 촬영 시점을 확정하는 근거는 아니다.

근본 원인은 **디자인 정의를 공유해도 화면을 조립하는 규칙은 두 벌**이라는 점이다. [DesignPreviewRoot](../../../src/KOTU.App/Appearance/DesignPreviewRoot.cs)는 실제 앱 컨트롤을 넣지 않고 [DesignPreviewRenderer](../../../src/KOTU.App/Appearance/DesignPreviewRenderer.cs)의 900×482 고정 예시를 Viewbox로 축소한다. 실제 앱은 기존 컨트롤·레이아웃을 보존하면서 LiveDesign으로 외형을 바꾼다. 같은 DesignCatalog·DesignSurface·아이콘 도형을 사용한다는 사실만으로 전체 결과가 같아지지 않는다.

| 항목 | 코드로 확정한 차이 |
|---|---|
| 좌우 패널 | Paper 미리보기는 Card(`#FFFDF6`)와 바깥 여백 8 DIP를 사용한다. 실제 패널은 Panel(`#E1D9C9`)을 사용하며 기존 도크 경계를 따른다. 첨부에서도 밝은 종이 패널과 더 어두운 전체 높이 패널로 구분된다. |
| 일반 타일 | 미선택·미체크 예시 타일은 Background(`#EEE9DF`), 실제 Card 역할 타일은 Card(`#FFFDF6`)를 쓴다. 색 정의가 달라진 것이 아니라 같은 정의에서 다른 역할을 선택한 것이다. [실제 적용](../../../src/KOTU.App/Appearance/LiveDesign.Appearance.cs) |
| 타일·화면 비율 | 예시는 타일 153×106과 3열·파일 6개를 고정한다. 실제 [ThumbnailExplorer](../../../src/KOTU.App/Controls/ThumbnailExplorer.xaml.cs)는 가용 폭/열 수로 폭을 정하고 높이를 폭+4 DIP로 계산한다. 실제 좌우 도크는 각각 25%이며 경로줄·정렬 도구 위치도 예시와 다르다. 배율을 같게 해도 이 구조 차이는 남는다. |
| 제목줄 | 예시는 Panel색의 제목줄을 직접 그리지만 실제 [TitleBarTheming](../../../src/KOTU.App/TitleBarTheming.cs)은 이전 사용자 결정에 따른 고정 브랜드색 `#15072E`를 사용한다. OS 강조색 문제로 판정하지 않는다. |
| 아이콘 색 | 예시는 팔레트 전경색을 명시한다. 실제 일반 폴더는 Foreground 없는 FontIcon이며 LiveDesign의 해당 경로는 기호·글꼴·크기만 바꾼다. 색 공급 경로가 다른 것은 확정이며 첨부의 검정 기호와 부합한다. 당시 검정 유효값을 공급한 정확한 상속·네이티브 상태는 이번 정적 진단에서 확정하지 않았다. |

긴 실제 폴더 트리와 빈 오른쪽 안내, 예시의 Locations·회의록 상세는 데이터·열린 파일 상태 차이다. 이 부분 자체를 스킨 적용 실패로 세지 않는다. Applied는 [선택 ID 일치](../../../src/KOTU.App/Appearance/DesignPicker.cs) 표식이며 화면 전체의 일치 판정이 아니다. 접힌 모서리는 두 첨부에서 보이고, 코드·설정도 Paper 선택을 가리킨다. 다른 10개 디자인도 별도 예시 구조를 공유하지만 이번 첨부 진단에서 차이 크기를 실측한 대상은 Folded paper뿐이다.

기존 아이콘 시험은 공통 도형, 디자인 검수기는 팔레트 갱신·미리보기 격리·기존 치수 보존 등을 검사한다. 미리보기 전체와 실제 탐색기의 화면 동등성을 검사한 것으로 볼 수 없으며, 이전 11종 관측도 이 대조의 통과 근거로 확대하지 않는다. 이번 결론은 첨부 색상 측정·코드 대조·독립 검토에 근거하고 새 실화면 조작은 없었다.

### 사용성을 보존한 대표 검수

진단 후 사용자는 기존에 촘촘하게 조정한 트리 줄 간격 등 사용성을 유지할 필요와, 미리보기의 미감이 여백에 의존할 가능성을 함께 제기했다. 11종을 일괄 재설계하기 전에 Folded paper 한 종류의 실제 검수본으로 평가하는 제안에 “그렇게 해보자”라고 동의했다.

첫 구현은 이를 현재 Paper의 세 색상 적용만 조정하는 시험으로 잘못 좁혔다. 두 캡처는 모두 개편 후 같은 아이콘·접힌 모서리·트리 밀도·배치를 사용하므로 색상 보정 전후만 보여 준다. 2026-11-23 사용자는 이 비교로 원래 질문에 답할 수 없다고 지적했다. 해당 시험의 실제 관측은 [실기기 기록](../../DEVICE-CHECKS.md#native-media)에 보존하되 스킨 비교 완료 판정을 취소한다.

유효한 기준 화면은 사용자가 명시한 다음 두 가지를 구분한다.

| 기준 | 판단할 수 있는 것 |
|---|---|
| 같은 Folded paper를 원안의 여백·줄 간격·비율로 적용한 화면 | 기존의 촘촘한 트리와 주요 조작부 크기를 보존한 안에서 미감·정보량·조작성이 어떻게 달라지는가 |
| 스킨 개편 전 UI | 아이콘·컨트롤·패널·타이포그래피를 포함해 스킨 개편으로 무엇이 달라졌는가 |

이번 미감과 밀도의 상충을 판단하는 직접 비교는 첫 번째이며, 두 번째는 개편 자체의 변화 기준이다. 스킨 도입 커밋은 `db101e7`(v0.433.0), 그 직전 소스 기준은 `f74a289`(v0.432.2)다. 현재 스킨에서 색만 되돌린 화면을 개편 전 UI로 부르지 않는다. 원안 배치의 실제 실행 버전이 없는 경우 새 검수용 구현과 정적 미리보기를 구분하며, 갤러리 예시를 실제 앱 화면으로 표시하지 않는다.

밀도를 보존한 적용안은 색뿐 아니라 Paper의 아이콘 조형·접힌 모서리·층·선·글꼴을 원안과 대조한다. 같은 창 크기·배율·폴더 목록·선택 상태로 트리 22-DIP 기준과 버튼 32×32·하단 44 DIP의 유지 여부, 화면당 폴더 수·긴 이름·체크/선택/포커스·입력 동작을 평가한다. 기존과 동일한 항목도 명시하며, 검증 없이 아이콘 모양 등이 새로 바뀌었다고 주장하지 않는다. 기존 브랜드 제목줄 결정은 유지한다.

대표 비교 단계의 범위는 공식 설치와 분리된 로컬 검수본이었다. 당시에는 제품 코드·나머지 10종이나 공식 배포를 바꾸지 않고 결과를 본 뒤 사용자가 진행 범위를 정하기로 했다.

2026-11-23 정정 후 실제 개편 전 소스 검수본, 같은 Paper의 원안 수치 재현본과 밀도 보존안을 실행해 비교했다. 재현본은 실제 탐색기에 원안의 행 32 DIP·이름 13 DIP·패널 바깥 여백 8 DIP·타일 3열/153:106 비율/14·10 DIP 간격을 적용한다. 실제 중앙 폭에 맞춰 타일을 확대하므로 절대 153×106 크기는 아니며, 기존 25:50:25 도크·경로줄·상위 폴더 타일·파일 미리보기를 유지한다. 폴더 아이콘 크기 38 DIP만 원안 수치로 맞추며 두 Paper 안의 글리프 계열 자체는 같다. 이를 당시 존재했던 원안 실행 버전이나 갤러리 전체 복제로 부르지 않는다. 상세 계약은 `artifacts/a431-review/layout-trial-contract.json`, 실제 관측과 복원은 [실기기 기록](../../DEVICE-CHECKS.md#native-media)에 둔다.

대표 비교의 판단은 **기존 밀도에서도 Paper의 아이콘·접힌 모서리·층·글꼴은 유지되지만 넓은 여백이 주는 인상까지 같지는 않다**는 것이다. 여유 배치는 긴 타일 이름에 유리하고 한 화면의 정보량은 줄어든다. 비교 완료 당시 제품 소스는 바꾸지 않았고 별도 검수 앱의 설정 복원·정상 종료까지 마쳤다.

2026-11-24 사용자는 기존 밀도를 유지하고 배치 대신 모양을 바꾸는 진행을 승인했다. 선택한 Folded paper의 밀도 보존안을 제품 반영의 기준으로 삼는다. 트리 22 DIP, 기존 버튼 크기·타일 배치와 패널 비율을 유지하고 Paper의 종이 면·테두리·접힌 모서리·아이콘·글꼴을 대조한다. 이미 제품에 있는 Paper 도형을 새로 만든 것으로 보고하지 않는다. 검수 환경변수나 원안 재현용 행 간격·타일 비율 패치는 제품에 포함하지 않는다. A431은 Paper에 한정하며, 이후 승인된 나머지 10종은 아래 A432에서 진행한다.

v0.433.4는 일반 대비의 Paper에서 실제 좌우 패널을 Card색, 일반 파일 타일의 기본 면을 Background색으로 연결한다. 선택·호버 등 상태색은 그 다음에 계산한다. 명시 색이 없는 폴더 아이콘에는 해당 Light/Dark 팔레트의 Foreground를, 소유 항목이 비활성이면 Muted를 적용한다. 외부에서 지정한 색·바인딩을 보존하고 디자인·고대비·소유 항목 변경과 Unload에서 소유한 색과 콜백을 해제한다. 기존 Paper 도형·글꼴과 배치는 그대로다. 실제 화면 확인과 코드 검토의 경계는 [실기기 기록](../../DEVICE-CHECKS.md#native-media)을 따르며, 배포·설치는 [공식 절차](../../development/official-release-and-install.md)로 진행한다.

<a id="a435"></a>
## A435 테마 전환과 필터 아이콘 색

v0.433.9는 탐색기 경로줄의 필터 아이콘이 최초 기본 브러시를 캐시하지 않는다. 필터가 없으면 기존 암시적 아이콘 스타일과 부모 버튼의 전경색을 상속하고, 활성 필터는 관리 아이콘 스타일을 기반으로 한 `ThemeResource AccentTextFillColorPrimaryBrush`로 표시한다. 필터 해제 시 활성 스타일의 로컬값을 지워 현재 테마·버튼 상태의 기본색으로 돌아간다. 필터 목록·선택 상태·도구 설명·배치·디자인별 기호와 글꼴은 유지한다. 실제 전환 관측과 한계는 [실기기 기록](../../DEVICE-CHECKS.md#native-media)을 따른다.

<a id="a432"></a>
## A432 나머지 디자인의 밀도 보존 외형 개선

2026-11-24 A431 공식 설치 확인 후 사용자가 나머지 10종에도 같은 방향의 진행을 승인했다. Precision line, Rounded humanist, Solid pictograms, Editorial typography, Terminal console, Mechanical controls, Bold frames, Dimensional tiles, Pixel grid, Hand-drawn ink를 미리보기와 대조한다. 색뿐 아니라 면·경계선·모서리·층·아이콘·타이포그래피의 실제 적용 차이를 확인하고, 이미 공유하는 조형은 새 변경으로 보고하지 않는다.

트리 22 DIP·기존 들여쓰기, 버튼 32 DIP·하단 44 DIP, 현재 타일 크기/열 수/간격·보기 모드, 패널 25:50:25와 기존 브랜드 제목줄을 유지한다. 미리보기의 넓은 여백·3열 비율이나 Editorial/Terminal의 예시 목록 배치를 실제 탐색기에 강제하지 않는다. 사용자 파일·콘텐츠 글꼴, 선택·체크·포커스·스크롤과 입력 경로도 보존한다. Paper의 면 매핑을 다른 디자인에 일괄 복사하지 않고 각 미리보기의 역할과 상태를 기준으로 결정한다.

디자인별 차이 분석 후 구현하며, 선택/체크·호버/눌림·비활성·Light/Dark·고대비·디자인 왕복과 새로 실현된 항목을 영향에 맞게 검증한다. 실제 관측과 코드 검토를 구분하고, 로컬 검수·버전/변경 설명·커밋/즉시 push·공식 배포·이 PC 공식 설치 대조까지 마친다. 공식 앱의 열린 사용자 작업은 기존 사전 확인·백업 절차로 보호한다.

v0.433.5는 일반 대비에서 정확한 탐색기 파일 타일 루트와 현재 소유 항목을 식별해 상태 장식을 한 계층에서 그린다. 일반 항목은 Frame의 상시 프레임, Editorial/Terminal의 구분선만 남기고 다른 7종의 면·외곽 장식은 제거한다. 체크 항목은 Panel, 선택 항목은 Selection 면을 쓰며 Solid 선택은 Accent 면과 OnAccent 파일명·폴더 기호를 짝지운다. 기존 내부 확장자 카드·미디어/문서 썸네일·명시 대비색·선택 외곽선·잘라내기 투명도는 각각의 기존 경로를 유지한다.

Editorial/Terminal 명령 버튼의 기본색은 Background/Foreground, 선택색은 Selection/Accent다. 입력 상자·메뉴·갤러리 Applied 표식은 별도 정책을 유지한다. 체크박스는 실제 20-DIP 표시 크기를 유지하면서 미리보기의 체크 전용 선 정책을 적용하며 라디오·혼합·비활성·고대비 상태의 의미는 바꾸지 않는다. 폴더색은 명시 값·바인딩·스타일을 보호하고 소유 항목/디자인/콘텐츠/고대비/Unload 변경 때 소유 색과 콜백을 해제한다. 체크는 기존 속성 콜백으로 현재 타일만 갱신하고, 새 루트가 로드되면 기존 관리 경로에 소유 항목을 다시 연결한다. 트리 선택색·글꼴 계열·크기·강조 관계는 변경하지 않았다. 실행 관측과 미확인 조건은 [실기기 기록](../../DEVICE-CHECKS.md#native-media)에 둔다.
