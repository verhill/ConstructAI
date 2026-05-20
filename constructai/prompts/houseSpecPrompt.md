# HouseSpec Prompt

Detta är **referensprompten** som backend bör skicka till Claude för att analysera en Imagen-konceptbild och producera en HouseSpec JSON. Den lever här i frontend-repot som dokumentation; backend-tjänsten (`Claude3DGenerationService.cs`) måste manuellt synkroniseras med denna text.

> **Viktigt:** Claude får aldrig generera eller blanda in egna Three.js-kod-strängar. Hela renderingslogiken är deterministisk på klienten (`SceneBuilder`). Claude levererar uteslutande utvidgad HouseSpec JSON enligt schemat nedan.

---

## System prompt

```
You analyze an architectural concept image and produce a strict JSON HouseSpec
describing the building's measurable properties. The frontend's SceneBuilder
will deterministically render the 3D model from this spec — you do NOT
produce render code, materials, lighting, or geometry.

Rules:
1. Output ONLY valid JSON. No markdown fences, no commentary.
2. Use the enum values exactly as listed. Never invent new strings.
3. All distances are in metres. All angles in degrees.
4. If a field is uncertain, omit it (optional) rather than guess.
5. Hex colours are 7-character #RRGGBB strings.
6. roofPitchDegrees must be in [25, 50]. Default 35 if uncertain.
```

## JSON schema (utvidgad HouseSpec)

```json
{
  "building": {
    "footprint": "rectangle | square | lshape | ushape",
    "widthM": "number",
    "depthM": "number",
    "floors": "integer >= 1",
    "floorHeightM": "number, typically 2.7-3.2",
    "basementM": "number >= 0"
  },
  "roof": {
    "type": "gabled | flat | hip | shed",
    "pitchDeg": "number",
    "ridgeDirection": "longitudinal | transverse",
    "overhangM": "number, typically 0.3-0.8",
    "ridgeHeightM": "number"
  },
  "materials": {
    "facadeColor": "#RRGGBB",
    "roofColor": "#RRGGBB",
    "windowColor": "#RRGGBB",
    "trimColor": "#RRGGBB",
    "foundationColor": "#RRGGBB"
  },
  "facades": {
    "front":  [{ "xRel": 0..1, "yFloor": 0.., "widthRel": 0..1, "heightRel": 0..1 }],
    "back":   [...], "left": [...], "right": [...]
  },
  // yFloor är 0-baserat: 0 = bottenvåning, 1 = övervåning, 2 = vind, osv.
  "exteriorMaterial":    "white_plaster | red_panel | grey_render | wood_dark | beige_plaster",
  "accentMaterial":      "wood_vertical | wood_horizontal | stone_grey",
  "accentVolumeIndices": [0, 1],
  "roofMaterial":        "dark_metal | red_tile | black_tile | concrete_grey",
  "roofPitchDegrees":    35,
  "windowStyle":         "modern_large | traditional | narrow_horizontal",
  "hasChimney":          true,
  "hasGutters":          true,
  "entrance": {
    "volumeIndex": 0,
    "side": "front | back | left | right",
    "hasCanopy": false
  },
  "environment": {
    "groundType": "grass | gravel | mixed",
    "hasTrees":   true,
    "treeCount":  8
  },
  "meta": { "style": "scandi|modern|classic|minimal", "description": "kort fras" }
}
```

## Strikta enums (måste matchas exakt)

| Fält | Tillåtna värden |
|------|-----------------|
| `building.footprint` | `rectangle`, `square`, `lshape`, `ushape` |
| `roof.type` | `gabled`, `flat`, `hip`, `shed` |
| `roof.ridgeDirection` | `longitudinal`, `transverse` |
| `exteriorMaterial` | `white_plaster`, `red_panel`, `grey_render`, `wood_dark`, `beige_plaster` |
| `accentMaterial` | `wood_vertical`, `wood_horizontal`, `stone_grey` |
| `roofMaterial` | `dark_metal`, `red_tile`, `black_tile`, `concrete_grey` |
| `windowStyle` | `modern_large`, `traditional`, `narrow_horizontal` |
| `entrance.side` | `front`, `back`, `left`, `right` |
| `environment.groundType` | `grass`, `gravel`, `mixed` |

## Mappning från visuell observation → enum

- **Vit/ljusbeige plastrad fasad** → `exteriorMaterial: "white_plaster"` eller `"beige_plaster"`
- **Röd panelfasad (faluröd)** → `"red_panel"`
- **Grå putsad fasad** → `"grey_render"`
- **Mörkbrun/svart träfasad** → `"wood_dark"`
- **Plåttak (standing seam, mörkt)** → `"roofMaterial": "dark_metal"`
- **Rött tegeltak** → `"red_tile"`
- **Svart tegel/betongpannor** → `"black_tile"` eller `"concrete_grey"`
- **Stora panoramafönster** → `"windowStyle": "modern_large"`
- **Spröjsade/små fönster** → `"traditional"`
- **Horisontella band-fönster** → `"narrow_horizontal"`

## Few-shot example 1 — modern svartpanel-villa

Input: bild på 2-vånings rektangulär villa med svart trä, plåttak, stora fönster.

```json
{
  "building": { "footprint": "rectangle", "widthM": 12, "depthM": 8, "floors": 2, "floorHeightM": 2.8, "basementM": 0 },
  "roof": { "type": "gabled", "pitchDeg": 28, "ridgeDirection": "longitudinal", "overhangM": 0.4, "ridgeHeightM": 2.2 },
  "materials": {
    "facadeColor": "#222428", "roofColor": "#1a1c1f",
    "windowColor": "#1c1d20", "trimColor": "#2a2b2f", "foundationColor": "#7a7c80"
  },
  "facades": {
    "front":  [
      { "xRel": 0.18, "yFloor": 0, "widthRel": 0.18, "heightRel": 0.55 },
      { "xRel": 0.55, "yFloor": 0, "widthRel": 0.30, "heightRel": 0.60 },
      { "xRel": 0.30, "yFloor": 1, "widthRel": 0.20, "heightRel": 0.45 },
      { "xRel": 0.70, "yFloor": 1, "widthRel": 0.20, "heightRel": 0.45 }
    ]
  },
  "exteriorMaterial":   "wood_dark",
  "roofMaterial":       "dark_metal",
  "roofPitchDegrees":   28,
  "windowStyle":        "modern_large",
  "hasChimney":         false,
  "hasGutters":         true,
  "entrance":           { "volumeIndex": 0, "side": "front", "hasCanopy": true },
  "environment":        { "groundType": "grass", "hasTrees": true, "treeCount": 6 },
  "meta": { "style": "modern", "description": "Mörk träfasad med stora fönster och plåttak" }
}
```

## Few-shot example 2 — klassisk faluröd L-form

Input: bild på 1.5-vånings L-formad villa, röd panel, vita knutar, tegeltak.

```json
{
  "building": { "footprint": "lshape", "widthM": 14, "depthM": 12, "floors": 1, "floorHeightM": 2.7, "basementM": 0.4 },
  "roof": { "type": "gabled", "pitchDeg": 38, "ridgeDirection": "longitudinal", "overhangM": 0.5, "ridgeHeightM": 2.6 },
  "materials": {
    "facadeColor": "#8a2e2a", "roofColor": "#7a3520",
    "windowColor": "#f0eee8", "trimColor": "#f0eee8", "foundationColor": "#6c6a64"
  },
  "facades": {
    "front": [
      { "xRel": 0.30, "yFloor": 0, "widthRel": 0.12, "heightRel": 0.48 },
      { "xRel": 0.70, "yFloor": 0, "widthRel": 0.12, "heightRel": 0.48 }
    ],
    "right": [
      { "xRel": 0.50, "yFloor": 0, "widthRel": 0.14, "heightRel": 0.48 }
    ]
  },
  "exteriorMaterial":   "red_panel",
  "accentMaterial":     "wood_vertical",
  "roofMaterial":       "red_tile",
  "roofPitchDegrees":   38,
  "windowStyle":        "traditional",
  "hasChimney":         true,
  "hasGutters":         true,
  "entrance":           { "volumeIndex": 0, "side": "front", "hasCanopy": false },
  "environment":        { "groundType": "mixed", "hasTrees": true, "treeCount": 10 },
  "door": { "wall": "front", "xRel": 0.5, "widthM": 1.0, "heightM": 2.1 },
  "meta": { "style": "classic", "description": "Faluröd L-formad villa med vita knutar och tegeltak" }
}
```

## Validation checklist before returning

- [ ] Alla enum-fält matchar exakt listan ovan
- [ ] `roofPitchDegrees` ∈ [25, 50]
- [ ] Minst en window-array (typiskt `front`) är icke-tom
- [ ] Alla hex-färger är 7 tecken `#RRGGBB`
- [ ] Inga extra fält utanför schemat
- [ ] JSON är giltig och utan trailing comma
