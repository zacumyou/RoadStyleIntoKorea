# 0.1.376

한국어
- 채우기 도구를 추가했습니다. 안쪽 반복선, 사선 빗금, V자 꺾새를 선택하고 간격과 빗금 방향을 조절할 수 있습니다.
- 도로 위에 꼭짓점을 찍어 채울 영역을 직접 지정할 수 있습니다. 미리보기에서 편집한 뒤 완료하거나 취소할 수 있습니다.
- 곡선 경계, 작은 틈이 있는 영역, 직접 그린 선과 자동 가장자리 선으로 둘러싸인 영역의 인식을 개선했습니다.
- 차선과 채우기가 도로 표면에 붙도록 개선하고, 채우기 모서리 마감을 다듬었습니다.
- 고속도로 차로 구분선의 교대 점선 표시를 개선하고 시가지 백색 차로 구분선을 그리기 도구에 추가했습니다.
- TLIK 연동 옵션을 켜면 ‘모두 추가’로 선택한 교차로에 한국 신호등 스타일을 함께 적용할 수 있습니다.
- 도로 업그레이드·차로 변경·채우기가 있는 도로 삭제 시 안정성을 보강하고, 일부 작업의 처리 부하를 줄였습니다.
- 투명 도로를 스타일 적용에서 제외했습니다. 투명 경로가 연결된 접속부의 공통 도색은 기본 상태를 유지합니다.
- 도구 메뉴와 채우기 편집 안내를 개선했습니다.

English
- Added fill markings: nested outlines, diagonal hatching and V-shaped chevrons, with adjustable spacing and mirrored hatching.
- Define a fill area manually by placing vertices on the road, then preview, edit, confirm or cancel it.
- Improved recognition of curved boundaries, small gaps and areas enclosed by drawn lines together with automatic edge markings.
- Improved road-surface alignment and the finish of fill corners.
- Improved alternating highway lane-divider dashes and added the urban white lane-divider drawing brush.
- With TLIK integration enabled, Add all can also apply Korean traffic-light styling at selected junctions.
- Improved handling of road upgrades, lane changes and deletion of roads with fill markings, and reduced work in several update paths.
- Excluded invisible roads from styling. Shared junction markings at connections to invisible paths retain their native appearance.
- Improved tool menus and fill-editing guidance.

# 0.1.233

한국어
- 신규 도로의 스타일 자동 적용을 켜고 끄는 옵션을 추가했습니다.
- 중앙분리대가 여러 개인 도로에서 중앙선을 하나씩 편집할 수 있습니다.
- 고가도로의 유도선·방지턱 표시와 유도선 끊김 처리를 개선했습니다.
- 자동 배수로 생성, 짧은 도로의 표지 겹침, 화면 밖으로 가려지는 표지 목록을 수정했습니다.

English
- Added an option to turn automatic styling of new roads on or off.
- Center lines can now be edited individually on roads with multiple medians.
- Improved guide line and speed hump rendering on elevated roads, and guide line gap handling.
- Fixed automatic gutter creation, overlapping markings on short roads, and marking lists opening off-screen.

# 0.1.225

한국어
- 전체 적용 속도를 개선하고, 일반도로·고속도로를 따로 적용할 수 있도록 했습니다.
- 도로 규모에 맞춰 횡단보도와 보도블록을 적용하고, 자동 노면 표지의 밀도를 줄였습니다.
- 교차로 정지선 누락과 구분선 돌출을 보정하고, 횡단보도에 너무 가까운 유턴 표지를 생략하도록 했습니다.
- 교차로 부근에서 직접 그린 차선이 일부 보이지 않는 현상을 개선했습니다.

English
- Improved Apply All performance and added separate options for ordinary roads and highways.
- Crosswalks and paving now adapt to road size, with fewer automatic road markings.
- Adjusted missing stop bars and divider overshoot at junctions, and omitted U-turn markings too close to crosswalks.
- Improved rendering of manually drawn lane markings near junctions.

# 0.1.215

한국어
- 화면 밖 도로도 저장된 스타일 복원이 계속 진행되도록 수정했습니다.
- 짧은 도로에서 속도·마름모 표지가 횡단보도와 겹치지 않도록 개선했습니다.
- 버스베이 전용 차로의 자동 표지와 보도 옆 배수로 위치를 보정했습니다.

English
- Saved road styles now continue restoring beyond the camera view.
- Improved spacing to keep speed and diamond markings clear of crosswalks on short roads.
- Adjusted automatic markings in dedicated bay lanes and gutter placement beside sidewalks.

한국어
- 점자블록에 다른 차선 무늬가 섞여 보이던 문제를 수정했습니다.
- I18NEveryWhere를 통한 사용자 번역을 지원합니다.

English
- Fixed incorrect lane markings appearing on tactile paving.
- Added support for community translations through I18NEveryWhere.
