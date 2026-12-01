// Должен НЕ компилироваться: проверяет, что заглушки ловят запись в read-only MotorStrength.
public class Neg { public void Run(LimbBehaviour l) { l.MotorStrength = 1f; } }
