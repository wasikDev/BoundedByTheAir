"""Symulacja jednego ubrania do pliku .npz: python3 sym.py kombinezon|koszula|spodnie katalog"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, scena, ubrania
scena.czysto(); v, f = getattr(ubrania, sys.argv[1])(); np.savez(f"{sys.argv[2]}/{sys.argv[1]}.npz", v=v, f=np.array(f)); print(sys.argv[1], len(v))
