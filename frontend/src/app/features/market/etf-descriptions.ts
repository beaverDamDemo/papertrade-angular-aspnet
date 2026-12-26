/** What each fund holds, in plain words. Only facts that do not date (no fees, yields or fund sizes). */
const DESCRIPTIONS: Record<string, string> = {
  SPY: 'About 500 of the largest US companies, across all industries. The larger the company, the bigger its share. A common choice for the US stock market as a whole.',
  DIA: '30 large, well-known US companies. Shares with a higher price count for more, so a few expensive ones have a lot of influence.',
  QQQ: 'About 100 of the largest non-financial companies on the Nasdaq exchange. Heavy in technology, so it tends to rise and fall more than the wider market.',
  IWM: 'About 2,000 smaller US companies. They can grow faster than large ones, but usually swing more.',
  VTI: 'Almost the whole US stock market in one fund: large, medium and small companies.',
  XLK: 'US technology companies from the S&P 500, such as software, hardware and chip makers. One sector only, so less spread out than the whole market.',
  XLF: 'US financial companies from the S&P 500: banks, insurers and other financial firms. Sensitive to interest rates and financial crises.',
  XLE: 'US energy companies from the S&P 500, mostly oil and gas. Closely tied to energy prices.',
  EFA: 'Large and medium companies in developed countries outside the US and Canada, such as Japan, the UK, France and Germany.',
  EEM: 'Large and medium companies in emerging markets, such as China, Taiwan and India. Higher growth potential with larger swings.',
  VWO: 'Companies of all sizes in emerging markets, such as China, Taiwan and India. Similar to EEM, but with more companies.',
  AGG: 'A broad mix of good-quality US bonds: government, mortgage-backed and corporate. Usually much steadier than stocks.',
  TLT: 'US government bonds that run for more than 20 years. Very low default risk, but the price moves strongly when interest rates change.',
  LQD: 'Bonds of financially solid US-dollar companies. Usually pays more than government bonds, with somewhat more risk.',
  SHY: 'US government bonds with 1 to 3 years left. One of the calmest funds here, with modest returns.',
  GLD: 'Physical gold held in vaults. Pays no income, and often moves differently from stocks and bonds.',
  VNQ: 'US real estate companies that own offices, apartments, shops, warehouses and similar property. Sensitive to interest rates.',
};

export const etfDescription = (symbol: string): string | null => DESCRIPTIONS[symbol] ?? null;
