"""Run the solver's unittest discovery suite in parallel by module."""

import argparse
from concurrent.futures import ProcessPoolExecutor, as_completed
import os
from pathlib import Path
import sys
from time import perf_counter
import unittest


def discover(pattern, filters):
    loader = unittest.TestLoader()
    if filters:
        loader.testNamePatterns = [part if "*" in part else f"*{part}*" for part in filters]
    modules = {}
    for test in cases(loader.discover("tests", pattern=pattern)):
        module = type(test).__module__
        if module == "unittest.loader":  # A discovery import error or module-level SkipTest.
            module = test.id().split(".", 3)[-1]
        modules.setdefault(module, unittest.TestSuite()).addTest(test)
    return modules


def cases(suite):
    for test in suite:
        if isinstance(test, unittest.TestSuite):
            yield from cases(test)
        else:
            yield test


def init_worker(search_path, pattern, filters):
    # Spawn adds its own sys.path entries. Start discovery with the same path
    # as the parent so test modules can also make their normal import-time changes.
    sys.path[:] = search_path
    global worker_modules
    worker_modules = discover(pattern, filters)


def run_module(module):
    start = perf_counter()
    result = unittest.TestResult()
    worker_modules.pop(module).run(result)
    details = [("FAIL", str(test), reason) for test, reason in result.failures]
    details += [("FAIL", str(test), "Unexpected success") for test in result.unexpectedSuccesses]
    details += [("ERROR", str(test), reason) for test, reason in result.errors]

    # unittest reports each failed subtest separately but runs its parent once.
    failed = {getattr(test, "test_case", test) for test, _ in result.failures}
    failed.update(result.unexpectedSuccesses)
    errors = {getattr(test, "test_case", test) for test, _ in result.errors}
    skipped = {getattr(test, "test_case", test) for test, _ in result.skipped}
    decided = failed | errors | skipped
    passed = result.testsRun - sum(isinstance(test, unittest.TestCase) for test in decided)
    counts = passed, len(failed - errors), len(errors), len(skipped - failed - errors)
    return result.testsRun, perf_counter() - start, counts, details


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("-j", type=int, default=min(4, os.cpu_count() or 1), help="worker processes")
    parser.add_argument("-k", action="append", default=[], metavar="PATTERN", help="unittest name filter")
    parser.add_argument("--pattern", default="test_*.py", help="test file glob")
    parser.add_argument("-m", "--modules", metavar="REGEX",
                        help="run only the modules whose name matches (verify.sh scopes the suite to the changed levels)")
    args = parser.parse_args()
    if args.j < 1:
        parser.error("-j must be at least 1")

    start = perf_counter()
    os.chdir(Path(__file__).resolve().parent)
    sys.path[0] = os.getcwd()  # Match `python -m unittest discover -s tests`.
    discovery_args = sys.path[:], args.pattern, args.k
    modules = discover(args.pattern, args.k)
    if args.modules:
        import re
        modules = {m: suite for m, suite in modules.items() if re.search(args.modules, m)}
        print(f"modules matching {args.modules!r}: {', '.join(sorted(modules)) or 'none'}", flush=True)
    results = {}
    if modules:
        with ProcessPoolExecutor(max_workers=min(args.j, len(modules)),
                                 initializer=init_worker, initargs=discovery_args) as pool:
            futures = {pool.submit(run_module, module): module for module in modules}
            for future in as_completed(futures):
                module = futures[future]
                ran, elapsed, counts, details = results[module] = future.result()
                status = "FAILED" if details else "OK"
                print(f"{module}: {ran} tests in {elapsed:.3f}s ({status})", flush=True)

    for module in sorted(results):
        for label, name, reason in results[module][3]:
            print(f"{label}: {name}\n{reason}")

    print("\nSlowest modules (up to 10):")
    slowest = sorted(results, key=lambda module: results[module][1], reverse=True)[:10]
    for module in slowest:
        print(f"  {results[module][1]:9.3f}s  {module}")

    total = sum(ran for ran, _, _, _ in results.values())
    passed, failed, errors, skipped = (sum(row[2][i] for row in results.values()) for i in range(4))
    print(f"\nRan {total} tests in {perf_counter() - start:.3f}s")
    print(f"Passed: {passed}, failed: {failed}, errors: {errors}, skipped: {skipped}")
    if failed or errors:
        print("FAILED")
        return 1
    print("OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
