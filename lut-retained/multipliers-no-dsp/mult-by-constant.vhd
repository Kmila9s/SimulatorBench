-- Ejerce: multiplicacion por constantes no potencia de 2 (x*10, x*7) y multiplicador 8x4 sin signo, todo combinacional con LUT.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity mu_mult_const is
  port (
    x     : in  unsigned(7 downto 0);
    k     : in  unsigned(3 downto 0);
    x10   : out unsigned(11 downto 0);
    x7    : out unsigned(10 downto 0);
    xk    : out unsigned(11 downto 0)
  );
end entity mu_mult_const;

architecture rtl of mu_mult_const is
begin
  x10 <= resize(x * to_unsigned(10, 4), 12);
  x7  <= resize(x * to_unsigned(7, 3), 11);
  xk  <= x * k;
end architecture rtl;
