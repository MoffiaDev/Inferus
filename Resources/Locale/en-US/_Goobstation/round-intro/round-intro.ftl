round-intro-prefix = You are...
# Inferus - "the" for a role only one player holds, "a(n)" otherwise
round-intro-job = {$count ->
    [1] the {$job}
   *[other] {INDEFINITE($job)} {$job}
}
# Inferus - "the" for a role only one player holds, "a(n)" otherwise
round-intro-antag-role = {$count ->
    [1] the {$antag}.
   *[other] {INDEFINITE($antag)} {$antag}.
}
round-intro-antag-hidden = You are secretly {$count ->
    [1] the {$antag}.
   *[other] {INDEFINITE($antag)} {$antag}.
}
round-intro-station = aboard {$station}.
round-intro-coworkers = Your coworkers:
round-intro-teammates = Your teammates:
