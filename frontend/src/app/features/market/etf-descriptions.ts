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
  XLV: 'US health care companies from the S&P 500: drug makers, medical devices and health insurers. Demand is fairly steady in good and bad times.',
  XLP: 'US makers and sellers of everyday goods from the S&P 500: food, drinks and household products. Often holds up better than the market in a crisis.',
  XLU: 'US electricity, gas and water companies from the S&P 500. Known for steady business and dividends, and sensitive to interest rates.',
  XLI: 'US industrial companies from the S&P 500: machinery, aircraft, railways and transport. Follows the ups and downs of the economy.',
  XLY: 'US companies from the S&P 500 that sell things people want rather than need: online shopping, cars, travel and restaurants. A few giants dominate it.',
  VUG: 'Large US companies expected to grow quickly, many of them in technology. Can rise more than the market, and fall more too.',
  VTV: 'Large US companies that look cheap compared to their profits, such as banks, health care and industrial firms. The counterpart to VUG.',
  VIG: 'US companies that have raised their dividend year after year. Mostly solid, established businesses.',
  VGK: 'Companies across developed Europe, such as the UK, France, Switzerland and Germany.',
  EWJ: 'Large and medium companies in Japan. The price in US dollars also moves with the yen.',
  EFA: 'Large and medium companies in developed countries outside the US and Canada, such as Japan, the UK, France and Germany.',
  EEM: 'Large and medium companies in emerging markets, such as China, Taiwan and India. Higher growth potential with larger swings.',
  VWO: 'Companies of all sizes in emerging markets, such as China, Taiwan and India. Similar to EEM, but with more companies.',
  AGG: 'A broad mix of good-quality US bonds: government, mortgage-backed and corporate. Usually much steadier than stocks.',
  TLT: 'US government bonds that run for more than 20 years. Very low default risk, but the price moves strongly when interest rates change.',
  LQD: 'Bonds of financially solid US-dollar companies. Usually pays more than government bonds, with somewhat more risk.',
  IEF: 'US government bonds with 7 to 10 years left. The middle ground between SHY and TLT: very low default risk, moderate price swings.',
  TIP: 'US government bonds whose value is adjusted for inflation. They protect against rising prices, but can still fall when interest rates rise.',
  HYG: 'Bonds of US-dollar companies with weaker finances. Pays more interest because the risk of default is higher, and often falls together with stocks.',
  SHY: 'US government bonds with 1 to 3 years left. One of the calmest funds here, with modest returns.',
  GLD: 'Physical gold held in vaults. Pays no income, and often moves differently from stocks and bonds.',
  SLV: 'Physical silver held in vaults. Pays no income, and usually swings much more than gold.',
  DBC: 'A mix of commodities such as oil, metals and farm products, held through futures contracts. Can rise with inflation, and long periods of losses are common.',
  VNQ: 'US real estate companies that own offices, apartments, shops, warehouses and similar property. Sensitive to interest rates.',

  CSPX: 'About 500 of the largest US companies. The European counterpart of SPY. Dividends are reinvested inside the fund.',
  CNDX: 'About 100 of the largest non-financial companies on the Nasdaq exchange. The European counterpart of QQQ. Dividends are reinvested inside the fund.',
  IUIT: 'US technology companies from the S&P 500. Close to XLK. One sector only, so less spread out than a broad fund.',
  IWDA: 'Large and medium companies in developed countries worldwide, most of them American. No emerging markets. Dividends are reinvested inside the fund.',
  VWRA: 'Large and medium companies from the whole world, developed and emerging, in one fund. The US is the largest part. Dividends are reinvested inside the fund.',
  VHYD: 'Companies worldwide that pay above-average dividends, often banks, energy and consumer goods. The fund pays the dividends out.',
  WSML: 'Smaller companies in developed countries worldwide. Usually swings more than funds with large companies.',
  VEUD: 'Companies across developed Europe, such as the UK, France, Switzerland and Germany. Close to VGK. The fund pays its dividends out.',
  EIMI: 'Large, medium and small companies in emerging markets, such as China, Taiwan and India. Close to EEM and VWO. Dividends are reinvested inside the fund.',
  AGGU: 'Good-quality bonds from governments and companies worldwide, protected against currency changes for US-dollar investors. Usually much steadier than stocks.',
  IBTA: 'US government bonds with 1 to 3 years left. The European counterpart of SHY: calm, with modest returns. Interest is reinvested inside the fund.',
  IGLN: 'Physical gold held in vaults, for European investors. Technically an ETC, not an ETF. Pays no income.',
};

/** Funds set up for EU investors, with their ISIN: tickers differ between exchanges, the ISIN does not. */
const EU_ISINS: Record<string, string> = {
  CSPX: 'IE00B5BMR087',
  CNDX: 'IE00B53SZB19',
  IUIT: 'IE00B3WJKG14',
  IWDA: 'IE00B4L5Y983',
  VWRA: 'IE00BK5BQT80',
  VHYD: 'IE00B8GKDB10',
  WSML: 'IE00BF4RFH31',
  VEUD: 'IE00B945VV12',
  EIMI: 'IE00BKM4GZ66',
  AGGU: 'IE00BDBRDM35',
  IBTA: 'IE00B3VWN179',
  IGLN: 'IE00B4ND3602',
};

/** The closest EU fund for a US one, where there is a good match. */
const EU_ALTERNATIVES: Record<string, string> = {
  SPY: 'CSPX',
  QQQ: 'CNDX',
  XLK: 'IUIT',
  VGK: 'VEUD',
  EEM: 'EIMI',
  VWO: 'EIMI',
  SHY: 'IBTA',
  GLD: 'IGLN',
};

/** Null for funds that are not set up for EU investors. */
export const euIsin = (symbol: string): string | null => EU_ISINS[symbol] ?? null;
export const euAlternative = (symbol: string): string | null => EU_ALTERNATIVES[symbol] ?? null;

export const etfDescription = (symbol: string): string | null => DESCRIPTIONS[symbol] ?? null;
