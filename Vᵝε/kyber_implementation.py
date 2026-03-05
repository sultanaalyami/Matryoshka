# بوابة كمية معلمة
import numpy as np
from qiskit import QuantumCircuit

def V_beta_epsilon(beta, epsilon):
    """
    بوابة كمية مع معاملات β و ε
    """
    # مصفوفة البوابة
    phase = beta * epsilon
    V = np.array([
        [np.cos(phase), -1j*np.sin(phase)],
        [-1j*np.sin(phase), np.cos(phase)]
    ])
    return V

# مثال
beta = np.pi/4    # معامل الدوران
epsilon = 0.1     # معامل صغير

gate_matrix = V_beta_epsilon(beta, epsilon)
print("مصفوفة البوابة Vᵝε:")
print(gate_matrix)
  