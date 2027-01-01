# Salaries
inferus-economy-salary-sender = Aetheris Dynamics
inferus-economy-salary-message = {$sender} transferred your salary: {$amount} credits.
inferus-economy-salary-wrapped-message = {$sender} transferred your salary: [bold]{$amount} credits[/bold].

# ATM window
inferus-economy-atm-company = AETHERIS DYNAMICS AUTOMATED TELLER
inferus-economy-atm-balance-label = Balance:
inferus-economy-atm-withdraw-header = WITHDRAW CASH
inferus-economy-atm-amount-placeholder = Amount
inferus-economy-atm-withdraw-button = Withdraw
inferus-economy-atm-transfer-header = TRANSFER
inferus-economy-atm-transfer-recipient-placeholder = Recipient character name
inferus-economy-atm-transfer-button = Transfer
inferus-economy-atm-flavor = Your credits, your character.

# ATM interactions
inferus-economy-atm-insufficient-funds = Insufficient credits: you need {$amount} credits.
inferus-economy-atm-cash-left = Your hands are full - the cash was left at the machine.
inferus-economy-atm-examine = This accepts spesos, and credits at a 2:1 ratio.
inferus-economy-character-credits = Credits: {$credits}
inferus-economy-atm-deposit-too-small = That stack of {$count} is worth too few credits to deposit.
inferus-economy-atm-deposited = Deposited {$amount} credits ({$fee} credit fee).

# Transfers
inferus-economy-atm-transfer-error-invalid-name = That name is not a valid transfer target.
inferus-economy-atm-transfer-error-no-recipient = No on-station recipient matches that name.
inferus-economy-atm-transfer-error-self = You cannot transfer credits to yourself.
inferus-economy-atm-transfer-error-ambiguous = Multiple recipients match that name, be more specific.
inferus-economy-atm-transfer-error-generic = The transfer failed. Try again.
inferus-economy-atm-transfer-sent = Transferred {$amount} credits to {$recipient}.
inferus-economy-atm-transfer-received = You received {$amount} credits from {$sender}.
inferus-economy-anonymous = Someone

# Paid vending machines
inferus-economy-vending-insufficient-funds = Insufficient credits: this item costs {$price} credits.
inferus-economy-vending-debited = Paid {$price} credits. Balance: {$balance} credits.
inferus-economy-vending-balance-label = Balance: {$balance} credits

# Admin commands
cmd-economy-give-desc = Gives credits to a player's current character.
cmd-economy-give-help = Usage: {$command} <user name> <amount>
cmd-economy-give-success = Gave {$amount} credits to {$username}'s character.
cmd-economy-setbalance-desc = Sets a player's current character credit balance.
cmd-economy-setbalance-help = Usage: {$command} <user name> <amount>
cmd-economy-setbalance-success = Set {$username}'s character balance to {$amount} credits.
cmd-economy-invalid-amount = Invalid amount.
cmd-economy-not-in-game = {$username} is not in the round, or has no loaded character balance.
cmd-economy-arg-user = Player username
cmd-economy-arg-amount = Amount in credits
cmd-economy-payday-desc = Pays a player's current character their salary immediately, skipping the wait until the next payroll cycle.
cmd-economy-payday-help = Usage: {$command} <user name>
cmd-economy-payday-success = Paid {$username}'s character their salary.
cmd-economy-payday-withheld = Could not pay {$username}'s character: pay withheld ({$reason}).
cmd-economy-payday-no-salary = {$username}'s character has no salary.
cmd-economy-payday-already-paid = {$username}'s character was already paid within the current payroll cycle.
cmd-economy-payday-no-station = {$username}'s character's account does not belong to a station payroll.
cmd-economy-payday-no-funds = The station payroll account has insufficient funds to pay {$username}'s character.
cmd-economy-payday-failed = Paying {$username}'s character's salary failed.

stack-credits = credits
inferus-economy-salary-sender-centralcommand = Central Command
inferus-economy-salary-sender-command = Aetheris Dynamics P.S.D.
inferus-economy-salary-sender-security = Aetheris Security
inferus-economy-salary-sender-medical = Portabellum Pharmaceuticals
inferus-economy-salary-sender-engineering = Opendoor Engineering
inferus-economy-salary-sender-science = NanoTrasen R&D
inferus-economy-salary-sender-logistics = Aetheris Logistics
inferus-economy-salary-sender-service = Cafelli's Culinary Consortium
