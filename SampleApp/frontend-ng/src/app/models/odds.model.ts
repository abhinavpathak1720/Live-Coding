export interface OddsUpdate {
  matchId: string;
  provider: string;
  marketType: string;
  odds: number;
  timestamp: string;
}

export interface BestOddsRow extends OddsUpdate {
  isHighlighted?: boolean;
}
