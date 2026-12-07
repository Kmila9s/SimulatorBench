-- Contraejemplo: RAM de 256x8 de un puerto con lectura sincrona y sin reinicio; cabe como RAM de bloque (SB_RAM40_4K) de forma obvia, asi que la regla de memoria en registros no debe aplicar.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity rm_ram256x8 is
  port (
    clk  : in  std_logic;
    we   : in  std_logic;
    addr : in  unsigned(7 downto 0);
    din  : in  std_logic_vector(7 downto 0);
    dout : out std_logic_vector(7 downto 0)
  );
end entity rm_ram256x8;

architecture rtl of rm_ram256x8 is
  type ram_t is array (0 to 255) of std_logic_vector(7 downto 0);
  signal ram : ram_t;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if we = '1' then
        ram(to_integer(addr)) <= din;
      end if;
      dout <= ram(to_integer(addr));
    end if;
  end process;
end architecture rtl;
