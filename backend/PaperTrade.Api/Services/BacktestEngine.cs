using PaperTrade.Api.Dto;

namespace PaperTrade.Api.Services
{
    /// <summary>Either a result or validation errors keyed like model-state keys ("Scenarios[0].Allocation").</summary>
    public record BacktestOutcome(BacktestResultDto? Result, IReadOnlyDictionary<string, string[]> Errors)
    {
        public bool IsValid => Errors.Count == 0;
    }

    /// <summary>
    /// Pure strategy backtest on weekly prices. No database access: the caller passes each requested symbol's
    /// ascending price series (unknown symbols are simply missing from the dictionary).
    ///
    /// Each week, in order: fund fee (from the second week), contribution (first price week of each month,
    /// including the start week), rebalance (first price week of each quarter/year, not the start week), then
    /// any cash is invested by target weights and the week's value is recorded. Fractional shares are kept at
    /// full decimal precision; money in the output is rounded to cents.
    /// </summary>
    public static class BacktestEngine
    {
        public const decimal WeightTolerance = 0.001m;
        private const int MoneyDecimals = 2;
        private const int ReturnDecimals = 6;
        /// <summary>Rebalance trades smaller than this are skipped so fees are not wasted on rounding noise.</summary>
        private const decimal MinRebalanceTrade = 1m;

        public static BacktestOutcome Run(BacktestRequestDto request, IReadOnlyDictionary<string, IReadOnlyList<PricePointDto>> prices)
        {
            var errors = new Dictionary<string, List<string>>();
            void Error(string key, string message)
            {
                if (!errors.TryGetValue(key, out var list))
                    errors[key] = list = [];
                list.Add(message);
            }

            var requestedStart = request.StartDate!.Value;
            var requestedEnd = request.EndDate!.Value;
            if (requestedEnd <= requestedStart)
            {
                Error(nameof(BacktestRequestDto.EndDate), "End date must be after the start date.");
                return Failed(errors);
            }

            var series = prices.ToDictionary(p => p.Key.ToUpperInvariant(), p => p.Value);
            var calendar = series.Values
                .SelectMany(s => s)
                .Select(p => p.Date)
                .Where(d => d >= requestedStart && d <= requestedEnd)
                .Distinct()
                .Order()
                .ToList();

            // Per-scenario checks first, so every problem is reported at once
            var scenarios = new List<(BacktestScenarioDto Scenario, (string Symbol, decimal Weight)[] Targets)>();
            for (var i = 0; i < request.Scenarios.Count; i++)
            {
                var scenario = request.Scenarios[i];
                var key = $"Scenarios[{i}]";
                var targets = scenario.Allocation.Select(a => (Symbol: a.Symbol.Trim().ToUpperInvariant(), a.Weight)).ToArray();

                if (scenario.InitialAmount <= 0 && scenario.MonthlyContribution <= 0)
                    Error($"{key}.InitialAmount", "Enter an initial amount or a monthly contribution.");
                if (Math.Abs(targets.Sum(t => t.Weight) - 1m) > WeightTolerance)
                    Error($"{key}.Allocation", "Weights must add up to 100%.");
                foreach (var duplicate in targets.GroupBy(t => t.Symbol).Where(g => g.Count() > 1))
                    Error($"{key}.Allocation", $"{duplicate.Key} is listed more than once.");
                foreach (var (symbol, _) in targets.DistinctBy(t => t.Symbol))
                {
                    if (!series.ContainsKey(symbol))
                        Error($"{key}.Allocation", $"Unknown ETF: {symbol}.");
                    else if (calendar.Count > 0 && !series[symbol].Any(p => p.Date == calendar[0]))
                        Error($"{key}.Allocation", $"{symbol} has no price for the start week ({calendar[0]:yyyy-MM-dd}).");
                }
                scenarios.Add((scenario, targets));
            }

            if (calendar.Count < 2)
                Error(nameof(BacktestRequestDto.StartDate), "There are fewer than two price weeks in this period.");

            if (errors.Count > 0)
                return Failed(errors);

            var results = scenarios
                .Select(s => RunScenario(s.Scenario, s.Targets, calendar, series))
                .ToList();
            return new BacktestOutcome(new BacktestResultDto(calendar[0], calendar[^1], results), new Dictionary<string, string[]>());
        }

        private static BacktestOutcome Failed(Dictionary<string, List<string>> errors) =>
            new(null, errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));

        private static ScenarioResultDto RunScenario(
            BacktestScenarioDto scenario,
            (string Symbol, decimal Weight)[] targets,
            IReadOnlyList<DateOnly> calendar,
            IReadOnlyDictionary<string, IReadOnlyList<PricePointDto>> series)
        {
            var shares = targets.ToDictionary(t => t.Symbol, _ => 0m);
            var weeklyFundFee = scenario.AnnualFeePercent / 100m / 52m;
            decimal cash = 0, invested = 0, tradeFees = 0, fundFees = 0;
            var tradeCount = 0;

            var points = new List<BacktestPointDto>(calendar.Count);
            decimal index = 1, peak = 1, maxDrawdown = 0, previousValue = 0;

            for (var week = 0; week < calendar.Count; week++)
            {
                var date = calendar[week];
                var price = targets.ToDictionary(
                    t => t.Symbol,
                    t => MarketCalculator.PriceAtOrBefore(series[t.Symbol], date)!.Value);
                decimal HoldingsValue() => shares.Sum(s => s.Value * price[s.Key]);

                // 1. Fund fee: a weekly slice of the expense ratio, taken by shrinking every position
                if (week > 0 && weeklyFundFee > 0)
                {
                    fundFees += HoldingsValue() * weeklyFundFee;
                    foreach (var symbol in shares.Keys.ToList())
                        shares[symbol] *= 1 - weeklyFundFee;
                }

                // 2. Contribution on the first price week of each month (the start week counts)
                decimal contribution = 0;
                if (week == 0)
                    contribution += scenario.InitialAmount;
                if (scenario.MonthlyContribution > 0 && (week == 0 || date.Month != calendar[week - 1].Month))
                    contribution += scenario.MonthlyContribution;
                cash += contribution;
                invested += contribution;

                // 3. Rebalance back to target weights
                if (week > 0 && IsRebalanceWeek(scenario.Rebalance, calendar[week - 1], date))
                    Rebalance();

                // 4. Put idle cash to work by target weights
                InvestCash();

                var value = HoldingsValue() + cash;
                points.Add(new BacktestPointDto(date, Money(value), Money(invested)));

                // Time-weighted index: this week's growth with the new money taken out
                if (week > 0)
                {
                    var growth = previousValue > 0 ? (value - contribution) / previousValue : 1m;
                    index *= growth;
                    peak = Math.Max(peak, index);
                    maxDrawdown = Math.Min(maxDrawdown, index / peak - 1);
                }
                previousValue = value;

                void Buy(string symbol, decimal amount)
                {
                    shares[symbol] += amount / price[symbol];
                    cash -= amount + scenario.FeePerTrade;
                    tradeFees += scenario.FeePerTrade;
                    tradeCount++;
                }

                void InvestCash()
                {
                    var spendable = cash - targets.Length * scenario.FeePerTrade;
                    if (spendable < MinRebalanceTrade)
                        return;
                    foreach (var (symbol, weight) in targets)
                        Buy(symbol, spendable * weight);
                }

                void Rebalance()
                {
                    var total = HoldingsValue() + cash;
                    // A sale must at least pay for its own fee
                    var minTrade = Math.Max(MinRebalanceTrade, scenario.FeePerTrade);
                    var deficits = new List<(string Symbol, decimal Amount)>();
                    foreach (var (symbol, weight) in targets)
                    {
                        var difference = shares[symbol] * price[symbol] - total * weight;
                        if (difference >= minTrade)
                        {
                            // Overweight: sell the excess
                            shares[symbol] -= difference / price[symbol];
                            cash += difference - scenario.FeePerTrade;
                            tradeFees += scenario.FeePerTrade;
                            tradeCount++;
                        }
                        else if (difference <= -minTrade)
                        {
                            deficits.Add((symbol, -difference));
                        }
                    }

                    // Underweight: buy back up, scaled down if fees leave less cash than needed
                    var spendable = cash - deficits.Count * scenario.FeePerTrade;
                    var needed = deficits.Sum(d => d.Amount);
                    if (deficits.Count == 0 || spendable < MinRebalanceTrade)
                        return;
                    var scale = Math.Min(1m, spendable / needed);
                    foreach (var (symbol, amount) in deficits)
                        Buy(symbol, amount * scale);
                }
            }

            var final = points[^1].Value;
            var years = (calendar[^1].DayNumber - calendar[0].DayNumber) / 365.25;
            decimal? cagr = years > 0 && index > 0
                ? Round((decimal)(Math.Pow((double)index, 1 / years) - 1))
                : null;

            var summary = new BacktestSummaryDto(
                final,
                Money(invested),
                invested > 0 ? Round(final / Money(invested) - 1) : 0,
                cagr,
                Round(maxDrawdown),
                Money(tradeFees),
                Money(fundFees),
                tradeCount);
            return new ScenarioResultDto(scenario.Name.Trim(), points, summary);
        }

        private static bool IsRebalanceWeek(RebalanceFrequency frequency, DateOnly previous, DateOnly current) => frequency switch
        {
            RebalanceFrequency.Yearly => current.Year != previous.Year,
            RebalanceFrequency.Quarterly => current.Year != previous.Year || (current.Month - 1) / 3 != (previous.Month - 1) / 3,
            _ => false
        };

        private static decimal Money(decimal value) => Math.Round(value, MoneyDecimals, MidpointRounding.AwayFromZero);
        private static decimal Round(decimal value) => Math.Round(value, ReturnDecimals, MidpointRounding.AwayFromZero);
    }
}
