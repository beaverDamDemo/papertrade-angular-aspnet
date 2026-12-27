// Friendly names for models generated from the backend's OpenAPI spec.
// Regenerate schema.d.ts with `npm run api:generate` (backend must be running).
import type { components, paths } from './schema';

export type Schemas = components['schemas'];
export type ApiPaths = paths;

export type UserDto = Schemas['UserDto'];
export type RegisterDto = Schemas['RegisterDto'];

// Market
export type AssetClass = Schemas['AssetClass'];
export type EtfSummaryDto = Schemas['EtfSummaryDto'];
export type EtfDetailDto = Schemas['EtfDetailDto'];
export type PricePointDto = Schemas['PricePointDto'];

// Auth
export type AuthResponseDto = Schemas['AuthResponseDto'];

// Portfolio and trading
export type PortfolioKind = Schemas['PortfolioKind'];
export type TradeSide = Schemas['TradeSide'];
export type PortfolioDto = Schemas['PortfolioDto'];
export type HoldingDto = Schemas['HoldingDto'];
export type TradeRequestDto = Schemas['TradeRequestDto'];
export type TradeDto = Schemas['TradeDto'];
export type TradeResultDto = Schemas['TradeResultDto'];
export type DividendDto = Schemas['DividendDto'];
export type TradePage = Schemas['TradeDtoPagedResult'];
export type ValuePointDto = Schemas['ValuePointDto'];
export type SimulationDto = Schemas['SimulationDto'];
export type SimulationSummaryDto = Schemas['SimulationSummaryDto'];
export type CreateSimulationDto = Schemas['CreateSimulationDto'];
export type RebalanceFrequency = Schemas['RebalanceFrequency'];
export type BacktestRequestDto = Schemas['BacktestRequestDto'];
export type BacktestScenarioDto = Schemas['BacktestScenarioDto'];
export type AllocationDto = Schemas['AllocationDto'];
export type BacktestResultDto = Schemas['BacktestResultDto'];
export type ScenarioResultDto = Schemas['ScenarioResultDto'];
export type BacktestPointDto = Schemas['BacktestPointDto'];
export type BacktestSummaryDto = Schemas['BacktestSummaryDto'];

// Admin
export type AdminUserDto = Schemas['AdminUserDto'];
export type PriceStatusDto = Schemas['PriceStatusDto'];
export type PriceRefreshResultDto = Schemas['PriceRefreshResultDto'];
export type PriceRefreshItemDto = Schemas['PriceRefreshItemDto'];
