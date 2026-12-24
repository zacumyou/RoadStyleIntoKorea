# 0.1.598

한국어

- 도시를 불러올 때 보도블록 에셋이 늦게 준비되면, 준비되는 대로 저장해 둔 보도블록을 다시 그려요. 일부 폭의 재질이 없어도 같은 디자인의 다른 폭을 찾아 적용해요.
- 설정에서 ‘필요 에셋 확인’을 누르면 보도블록, 차선, 데칼, 교통표지판 등을 종류별로 확인할 수 있어요. 누락된 항목을 더 쉽게 찾을 수 있도록 결과를 자세히 표시해요.
- 구독한 에셋이 많을 때 같은 항목을 반복해서 찾는 작업을 줄였어요. 보도블록이나 표지판이 준비될 때 도시 전체의 차선을 불필요하게 다시 그리는 일도 줄였어요.

English

- If paving assets load late, the mod redraws your saved paving as soon as the assets are ready. If a material is missing for one width, it can use another width of the same design.
- The required asset check in Settings now shows separate results for paving, lane markings, decals, traffic signs and more, so you can see which items are missing.
- The mod spends less time searching for the same assets in large collections. It also avoids unnecessary citywide lane marking updates when paving or signs become available.

# 0.1.596

한국어 · 0.1.596 핫픽스

- 도시를 불러올 때 일부 에셋이 늦게 준비되면 진행 표시가 사라지지 않고 샛길도 적용되지 않던 문제를 수정했어요. 대기가 길어져도 편집을 계속할 수 있고, 에셋이 준비되면 저장된 도로 스타일 복원이 다시 시작돼요.
- 선택한 보도블록에 필요하지 않은 폭의 에셋이 없어도 해당 보도블록을 적용할 수 있어요. 진행 창에 내부 코드가 보이던 문제도 수정했어요.
- ‘채우기’가 중앙분리대 사이의 빈 공간을 더 잘 인식해요. ‘평행 넷레인 만들기’에서는 고가도로 난간의 안쪽·중앙·바깥쪽에 맞춰 양쪽으로 드래그할 수 있어요.

English · 0.1.596 Hotfix

- Fixed a loading issue that could leave the progress panel open and prevent side road entrances from being applied. If assets take too long to load, you can keep editing. Saved road styles resume restoring when the assets become available.
- You can now apply sidewalk paving even if an unused width is missing. The progress panel also shows translated messages instead of internal labels.
- Fill now detects more gaps between median barriers. When placing parallel net lanes, you can snap to the inside, center or outside of elevated road railings and drag along both sides.

# 0.1.593

한국어

이번 업데이트에서는 교차로와 갓길을 더 쉽게 꾸밀 수 있어요.

- **갓길에 빗금을 한 번에 그려 보세요.** ‘채우기 → 갓길’에서 한 구간을 클릭하거나 이어진 구간을 드래그하세요. 바로 적용되며, 양쪽에서 빗금이 대칭을 이루고 곡선과 연결부에서도 간격이 이어져요. 다시 편집하려면 표시를 우클릭하세요.
- **교차로에 정차금지지대를 추가하세요.** ‘채우기 → 정차금지지대’에서 교차로를 선택하면 노란 테두리와 짧은 빗금이 그려져요. 삼거리에서는 보도와 횡단보도 위치를 고려해 크기를 맞춰요.
- **합류부와 분기부를 더 쉽게 채울 수 있어요.** 기본 차선과 일부 열린 경계도 인식해요. 경계 사이가 벌어져 있다면 ‘경계 틈 인식 범위’ 슬라이더를 조절하세요. 같은 방향으로 갈라지는 구간에는 사선 빗금이 자동으로 선택돼요.
- **방음벽을 도로 양쪽에 함께 놓으세요.** ‘평행 넷레인 만들기 → 양쪽으로’를 켜고 좌우 위치를 0.1m씩 조절할 수 있어요. Ctrl을 누른 채 클릭하면 상세 배치에서 길이를 조절할 수 있어요. 교량 연결부에서 드래그가 끊기던 문제도 개선했어요.
- **갈매기표지**를 새로 놓을 때 ‘방음벽 밀착’을 선택하거나 좌우 위치와 높이를 0.1m씩 조절하세요. 이미 놓은 표지는 그대로 유지돼요.
- **노면 표지**에 좌회전·우회전·직진·유턴 금지 표시가 추가됐어요. 새 표시가 보이지 않으면 같은 플레이셋에서 CS KR Road Netlane and Decal Pack이 0.1.4 이상으로 업데이트됐는지 확인하세요. 표시는 도로를 꾸미는 용도이며 차량의 통행 규칙은 바뀌지 않아요.
- **검색창**에 ‘갓길’이나 ‘정차금지지대’처럼 도구 안의 기능 이름을 입력해도 해당 도구를 찾을 수 있어요.

English

This update makes it easier to mark junctions and highway shoulders.

- **Hatch a whole shoulder in one pass.** In Fill → Shoulder, click one section or drag along connected sections. Markings apply immediately. The two sides mirror each other, and spacing follows curves and connections. Right-click a fill to edit it.
- **Mark a keep-clear area.** Choose Fill → Keep Clear and select a junction to draw a yellow outline with short diagonal strokes. At T-junctions, the box takes sidewalks and crosswalks into account.
- **Fill merges and forks more easily.** Automatic detection now recognizes built-in markings and some open boundaries. Adjust the gap slider if the lines do not meet. Same-direction forks default to diagonal hatching.
- **Place barriers on both sides at once.** In Parallel Net Lanes, enable both sides and adjust the lateral offset in 0.1 m steps. Ctrl-click for detailed placement and length adjustments. Dragging across bridge connections is more reliable.
- **Place new chevron signs** close to a noise barrier or adjust their height and lateral position in 0.1 m steps. Existing signs stay in place.
- **Four new road decals** show no left turn, no right turn, no straight ahead and no U-turn. If they are missing, check that CS KR Road Netlane and Decal Pack is at version 0.1.4 or later in the same playset. These markings are visual only and do not change traffic rules.
- **Search** now finds tools by the features inside them. Try “shoulder” or “keep clear”.

# 0.1.566

한국어

**새 필수 에셋 [CS KR Modular Road Signs](https://mods.paradoxplaza.com/mods/172898/Windows)를 구독하고 기존 도로 팩과 함께 같은 플레이셋에서 켜 주세요.**

- **시설 → 교통표지 설치**에서 도로에 커서를 올리면 주변 교차로와 도로 모양에 맞는 표지를 추천해 드립니다. 추천 목록은 커서를 패널로 옮겨도 남아 있습니다.
- **Shift + 클릭**으로 표지를 최대 세 장까지 골라 막대에는 세로로, 램프에는 가로로 달 수 있습니다. 표지마다 보조표지를 따로 고르거나, **부착하기**로 기존 가로등과 신호등 기둥을 활용해 보세요.
- **시설 → 갈매기표지**에서 **자동**을 선택하면 커브와 진행 방향에 맞춰 표지가 놓입니다. 밤에도 잘 보이게 하려면 **발광 자동**을 선택하세요.
- **모두 추가**로 도로에 맞는 교통표지를 함께 설치할 수 있습니다. 횡단보도는 양방향 합계 4차로 이상이면 두 줄, 그보다 좁으면 한 줄로 배치하고 2차로 이하에서는 화살표를 생략합니다.
- 자주 쓰는 에셋은 별표로 모아 두세요. 평행 넷레인은 **Ctrl**을 누르고 배치하면 양쪽 끝을 조절한 뒤 **Enter**로 확정할 수 있습니다.
- 합류·분기 구간에서 차선이 끊기거나 경사로에서 중앙선이 가려지는 현상을 줄였습니다.
- Move It으로 교차로를 옮기면 드래그를 마친 뒤 유도선과 채우기가 새 위치에 맞춰집니다. 불도저로 표지를 철거하거나 여러 구간의 보도블록을 한꺼번에 바꿀 때도 처리 부담을 줄였습니다.

English

**Please subscribe to [CS KR Modular Road Signs](https://mods.paradoxplaza.com/mods/172898/Windows) and enable it in the same playset as the existing road pack. Both packs are required.**

- Open **Road facilities → Traffic signs** and hover over a road for suggestions based on nearby junctions and bends. The suggestions stay visible when you move back to the panel.
- **Shift-click** to choose up to three signs. Stack them vertically on a post or side by side on a lamp arm. Pick a supplementary plate for each sign or use **Attach** to mount signs on existing streetlights and traffic signal poles.
- In **Road facilities → Chevron signs**, choose **Automatic** to match the bend and direction of travel, or **LED Automatic** for signs that light up at night.
- **Add all** can now place traffic signs along with road markings. Automatic crosswalks use two rows on roads with four or more lanes in total and one row on narrower roads. Roads with one or two lanes omit pedestrian arrows.
- Star frequently used assets to find them again. Hold **Ctrl** when placing a parallel net lane to adjust both ends, then press **Enter** to confirm.
- Lane lines connect more consistently at merges and forks, and center lines are easier to see on slopes.
- When you move a junction with Move It, guidance lines and fills realign after you finish dragging. Bulldozing signs and changing paving across many road sections also take less processing time.

# 0.1.521

한국어

- 기본 차로 구분선에 한국 시가지 점선을 적용합니다. 새 도로의 보도는 원래 모습을 유지하며, 보도블록은 직접 놓거나 자동 적용을 켤 수 있습니다.
- 구분선 한 줄을 클릭해 실선으로 바꾸고, 드래그해 다음 구간까지 이어서 적용할 수 있습니다. 교차로와 합류부에서도 통행 경로에 맞게 차선이 이어지도록 개선했습니다.
- 채우기 선의 색상과 굵기, 자동 영역 인식 범위를 조절할 수 있습니다. 접속부의 보도에서도 점자블록과 자전거도로를 미리 보고 연속으로 배치할 수 있습니다.
- 도시를 불러올 때 준비된 도로부터 저장된 스타일을 복원하고 로딩 화면에 복원 진행률을 표시합니다.

English

- Standard lane dividers now use Korean urban dashes by default. New roads keep their original sidewalks. Place paving by hand or turn on automatic paving.
- Click a divider to make it solid, or drag to continue across segments. Markings now follow traffic paths more closely at junctions and merges.
- Adjust fill color, line thickness and automatic area detection range. Preview tactile paving and sidewalk cycle strips at junctions and drag to place them across segments.
- Saved styles start returning as roads become ready. The loading screen shows restoration progress.

# 0.1.481

한국어
- Cities: Skylines II 1.7 패치에 맞춰 모드를 업데이트했습니다.

English
- Updated for the Cities: Skylines II 1.7 patch.

# 0.1.480

한국어

- 평행 넷레인으로 펜스 같은 시설물을 놓을 때 차도 가장자리·보도 경계·도로 중앙에 더 쉽게 맞출 수 있습니다. 고가도로와 절토 구간에서도 도로 높이를 따르도록 개선했습니다. 이어 그릴 때 같은 위치를 우선하며, 기존 시설물과 이어질 끝점은 원으로 표시합니다.
- ‘차선 만들기’로 그린 선은 끝점을 드래그해 옮길 수 있습니다. ‘채우기’는 조건을 충족하면 한쪽이 열린 경계도 자동으로 찾습니다.
- ‘모두 추가’로 여러 도로를 드래그해 선택하면, 그 구간이 공유하는 교차로에서도 선택한 진입로의 횡단보도에 스타일이 적용됩니다.
- 하단 도구 패널을 접거나 확대할 수 있습니다. 평행 넷레인 에셋을 스크롤하는 동안에도 간격·높이·방향 설정이 보입니다. 일부 언어의 글자가 네모로 표시되는 문제도 수정했습니다.

English

- Parallel net lanes snap more readily to the road edge, curb or center. Roadside features follow road height more closely on elevated and sunken roads. Dragging favors the same alignment, with a circle marking where an existing feature will connect.
- Drag the endpoints of lines placed with Draw Line. Fill can also detect some boundaries with an open side.
- When you drag over several roads with Add All, crosswalk styling can also apply to the selected approaches at shared intersections.
- Fold or enlarge the lower tool panels. Spacing, height and direction stay visible while you scroll through parallel net lane assets. Fixed missing glyphs in some languages.

# 0.1.469

한국어

- 모드 화면을 24개 언어로 사용할 수 있습니다. 게임은 그대로 두고 이 모드의 메뉴와 도구 설명만 다른 언어로 바꿀 수 있습니다.
- ‘평행 넷레인’으로 도로 가장자리나 직접 그린 차선을 따라 시설물을 나란히 놓을 수 있습니다. 간격과 높이를 조절하고 최근 사용한 항목을 다시 선택할 수 있습니다.
- 보도블록 도구에서 현재 플레이셋의 바닥 재질을 선택하고 무늬 방향을 정할 수 있습니다. 점자블록과 보도 자전거도로도 원하는 경로를 따라 직접 그릴 수 있습니다.
- 설정에서 같은 방향의 차로 사이에 한국 시가지형 흰색 점선을 사용할 수 있습니다. 채우기 표시는 도로 위에서 선택해 색을 바꾸거나 지울 수 있습니다.
- 도구 패널에서 최근 사용한 도구를 찾기 쉬워졌고, 아래쪽 선택 목록은 손잡이를 끌어 높이를 조절할 수 있습니다.

English

- Use the mod in 24 languages. You can change its menus and tooltips while keeping the rest of the game in your preferred language.
- Use Parallel net lanes to place roadside features alongside a road edge or a line you drew. Adjust their spacing and height, or pick an item from your recent selections.
- Choose sidewalk surfaces from your playset and set the pattern direction. You can also draw tactile paving and sidewalk cycle strips along your own paths.
- An optional setting gives lanes going in the same direction Korean-style white dashed dividers. Click a fill marking on the road to change its color or remove it.
- Recently used tools are easier to find. Drag the handle on a lower selection panel to give its list more room.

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
