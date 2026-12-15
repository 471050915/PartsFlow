import http from './http'
import type { CustomerRankRow, DailyRevenueRow, SlowMovingRow, TechPerfRow } from './types'

export const dailyRevenue = (from?: string, to?: string) =>
  http.get<never, DailyRevenueRow[]>('/reports/daily-revenue', { params: { from, to } })

export const techPerformance = (from?: string, to?: string) =>
  http.get<never, TechPerfRow[]>('/reports/tech-performance', { params: { from, to } })

export const slowMoving = (days = 90) =>
  http.get<never, SlowMovingRow[]>('/reports/slow-moving', { params: { days } })

export const customerRanking = (from?: string, to?: string, top = 10) =>
  http.get<never, CustomerRankRow[]>('/reports/customer-ranking', {
    params: { from, to, top },
  })
