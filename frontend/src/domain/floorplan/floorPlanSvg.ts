export type FloorSvgLevel = {
  level: number;
  label: string;
  svgContent: string;
};

export type FloorSvgDetailRow = {
  label: string;
  value: string;
};

export type FloorSvgRoomPanel = {
  id: string;
  title: string;
  area: string;
  headerColor: string;
  levelLabel: string;
  details: FloorSvgDetailRow[];
  features: string[];
  note: string;
};

export type FloorSvgLayoutMeta = {
  title: string;
  subtitle: string;
  defaultPanelTitle: string;
  defaultPanelDescription: string;
  defaultPanelStats: string;
  hintText: string;
};
